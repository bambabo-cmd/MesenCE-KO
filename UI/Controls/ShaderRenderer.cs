// GPU presentation for frames produced by the unmodified Mesen core.
// Mesen KO, 2026-11-20. GPL-3.0-or-later.
using Avalonia;
using Avalonia.Controls;
using Avalonia.OpenGL;
using Avalonia.OpenGL.Controls;
using Avalonia.Threading;
using Mesen.Config;
using Mesen.Interop;
using Mesen.Utilities;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace Mesen.Controls;

public sealed unsafe class ShaderRenderer : OpenGlControlBase
{
	private const int Texture2D = 0x0DE1, Rgba = 0x1908, Rgba8 = 0x8058, Rgba16f = 0x881A, Srgb8Alpha8 = 0x8C43, UnsignedByte = 0x1401, Float = 0x1406;
	private const int Framebuffer = 0x8D40, ColorAttachment = 0x8CE0, Complete = 0x8CD5, ColorBuffer = 0x4000, Texture0 = 0x84C0;
	private const int SourceInput = -1, OriginalInput = -2, FeedbackInput = -3, HistoryInput = -100, LutInput = 1000;
	private const string StockSource = "#if defined(VERTEX)\nin vec4 VertexCoord; in vec2 TexCoord; uniform mat4 MVPMatrix; out vec2 uv; void main(){gl_Position=MVPMatrix*VertexCoord;uv=TexCoord;}\n#else\nin vec2 uv; out vec4 FragColor; uniform sampler2D Texture; void main(){FragColor=vec4(texture(Texture,uv).rgb,1.0);}\n#endif\n";
	private static readonly float[] Matrix = { 2, 0, 0, 0, 0, 2, 0, 0, 0, 0, 1, 0, -1, -1, 0, 1 };
	private static readonly float[] NormalQuad = { 0,0,0,1,0,0, 1,0,0,1,1,0, 0,1,0,1,0,1, 1,1,0,1,1,1 };
	private static readonly float[] FlippedQuad = { 0,0,0,1,0,1, 1,0,0,1,1,1, 0,1,0,1,0,0, 1,1,0,1,1,0 };
	private readonly object _frameLock = new();
	private readonly object _settingsLock = new();
	private sealed record RequestedSettings(bool Enabled, string Path, Dictionary<string,float> Parameters, int Revision);
	private RequestedSettings _settings = new(false, "", new(), -1);
	private uint[] _pixels = Array.Empty<uint>();
	private int _width, _height;
	private long _frameSerial, _uploadedSerial = -1, _lastFeedbackSerial = -1;
	private int _textureWidth, _textureHeight, _revision = -1, _viewWidth, _viewHeight;
	private int _historyRevision = -1;
	private bool _awaitFreshFrameAfterReset;
	private long _resetAtSerial = -1;
	private int _sourceTexture, _vertexBuffer, _vertexArray;
	private int _maxTexture = 8192, _maxTextureUnits = 8, _maxCombinedTextureUnits = 8;
	private bool _es, _feedbackReady, _borderClamp;
	private GlInterface? _gl;
	private GlExtras? _extra;
	private ProgramState? _stock;
	private List<PassState> _passes = new();
	private List<Target> _inputHistory = new();
	private List<LutState> _luts = new();
	private readonly Dictionary<(bool Linear, string Wrap, bool Mipmap), int> _samplers = new();
	private SlangShader? _slang;
	private Target _slangOutput = new();
	private long _slangSerial = -1;
	private int _slangInputWidth, _slangInputHeight, _slangHistoryRevision = -1;
	private ShaderPreset? _preset;
	private Dictionary<string, float> _values = new();
	public event Action<bool>? PresentationChanged;
	private bool _presenting;

	private sealed class ProgramState
	{
		public int Id;
		public Dictionary<string, int> Uniforms = new(StringComparer.Ordinal);
		public Dictionary<string, int> Attributes = new(StringComparer.Ordinal);
		public List<(int Location, int Source)> Samplers = new();
		public int HistoryCount;
	}
	private sealed class Target
	{
		public int Texture, Fbo, Width, Height;
	}
	private sealed class PassState
	{
		public ShaderPass Spec = new();
		public ProgramState Program = new();
		public Target Output = new();
		public Target History = new();
	}
	private sealed class LutState
	{
		public ShaderLut Spec = new();
		public Target Image = new();
	}

	public void SubmitFrame(SoftwareRendererSurface surface)
	{
		long count = (long)surface.Width * surface.Height;
		if(surface.FrameBuffer == IntPtr.Zero || count < 1 || count > 32 * 1024 * 1024 || surface.Width > 8192 || surface.Height > 8192) return;
		lock(_frameLock) {
			if(_pixels.Length != count) _pixels = new uint[(int)count];
			uint* source = (uint*)surface.FrameBuffer;
			// Core is BGRA. Upload RGBA to work with both desktop OpenGL and ANGLE ES3.
			for(int i = 0; i < count; i++) { uint v = source[i]; _pixels[i] = (v & 0xFF00FF00) | ((v & 0xFF) << 16) | ((v >> 16) & 0xFF); }
			_width = (int)surface.Width; _height = (int)surface.Height; _frameSerial++;
		}
	}

	public void RefreshSettings()
	{
		VideoConfig config = ConfigManager.Config.Video;
		RequestedSettings next = new(config.ShaderEnabled, config.ShaderPreset, new(config.ShaderParameters), ShaderRuntime.Revision);
		lock(_settingsLock) _settings = next;
		if(!next.Enabled) SetPresenting(false);
		else if(_gl == null) {
			ShaderRuntime.Report("GPU 셰이더 초기화 중 · 원본 화면 유지");
			DispatcherTimer.RunOnce(() => {
				lock(_settingsLock) if(_settings.Enabled && _settings.Revision == next.Revision && _gl == null)
					ShaderRuntime.Report("GPU 셰이더를 초기화하지 못했습니다. 원본 화면을 유지합니다. 그래픽 드라이버 / OpenGL 3.3 또는 ES 3.0 지원을 확인하세요.");
			}, TimeSpan.FromSeconds(5));
		}
		RequestNextFrameRendering();
	}

	private void SetPresenting(bool value)
	{
		if(value == _presenting) return;
		_presenting = value;
		Dispatcher.UIThread.Post(() => PresentationChanged?.Invoke(value));
	}

	protected override void OnOpenGlInit(GlInterface gl)
	{
		try {
			_gl = gl;
			_es = gl.ContextInfo.Version.Type == GlProfileType.OpenGLES;
			GlVersion version = gl.ContextInfo.Version;
			if(version.Major < 3 || !_es && version.Major == 3 && version.Minor < 3) throw new InvalidOperationException("셰이더에는 OpenGL 3.3 또는 OpenGL ES 3.0 이상이 필요합니다.");
			_extra = new GlExtras(gl);
			_extra.GetInteger(0x0D33, out _maxTexture);
			_extra.GetInteger(0x8872, out _maxTextureUnits);
			_extra.GetInteger(0x8B4D, out _maxCombinedTextureUnits);
			_maxTexture = Math.Min(_maxTexture, 8192);
			_borderClamp = !_es || HasExtension("GL_EXT_texture_border_clamp") || HasExtension("GL_OES_texture_border_clamp");
			_stock = Compile(StockSource);
			_sourceTexture = gl.GenTexture();
			_vertexBuffer = gl.GenBuffer();
			_vertexArray = gl.GenVertexArray();
			_revision = -1; _uploadedSerial = -1; _textureWidth = 0; _textureHeight = 0;
			ShaderRuntime.Report("GPU 셰이더 준비됨 · " + gl.Renderer + " · " + gl.Version);
		} catch(Exception ex) { ShaderRuntime.Report("셰이더 초기화 실패 · 원본 화면으로 복구: " + ex.Message); SetPresenting(false); }
	}

	protected override void OnOpenGlLost()
	{
		_slang?.AbandonLostContext(); _slang = null; _slangOutput = new(); _slangSerial = -1;
		_gl = null; _extra = null; _stock = null; _passes.Clear(); _preset = null;
		_inputHistory.Clear(); _luts.Clear(); _samplers.Clear();
		_sourceTexture = _vertexBuffer = _vertexArray = 0; _revision = -1;
		SetPresenting(false);
		ShaderRuntime.Report("그래픽 장치가 변경되었습니다. 셰이더 재초기화 중.");
	}

	protected override void OnOpenGlDeinit(GlInterface gl)
	{
		DestroySlang();
		DestroyPasses(_passes);
		DestroyHistory(_inputHistory); DestroyLuts(_luts);
		foreach(int id in _samplers.Values) { int sampler = id; _extra?.DeleteSamplers(1, &sampler); }
		_samplers.Clear();
		if(_stock != null) gl.DeleteProgram(_stock.Id);
		int sourceTexture = _sourceTexture;
		if(sourceTexture != 0) gl.DeleteTextures(1, &sourceTexture);
		if(_vertexBuffer != 0) gl.DeleteBuffer(_vertexBuffer);
		if(_vertexArray != 0) gl.DeleteVertexArray(_vertexArray);
		_gl = null; _extra = null; _stock = null; _preset = null;
		_sourceTexture = _vertexBuffer = _vertexArray = 0;
		SetPresenting(false);
	}

	protected override void OnOpenGlRender(GlInterface gl, int fb)
	{
		RequestedSettings settings;
		lock(_settingsLock) settings = _settings;
		if(_gl == null || _extra == null || _stock == null || _sourceTexture == 0 || !settings.Enabled) return;
		int width, height; long serial;
		double scale = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
		int viewW = Math.Max(1, (int)Math.Round(Bounds.Width * scale));
		int viewH = Math.Max(1, (int)Math.Round(Bounds.Height * scale));
		try {
			gl.Disable(0x0B71); gl.Disable(0x0BE2); gl.Disable(0x0B44); gl.Disable(0x0C11);
			if(!_es) gl.Disable(0x8DB9);
			gl.BindVertexArray(_vertexArray);
			int historyRevision = ShaderRuntime.HistoryRevision;
			bool resetHistory = _historyRevision != historyRevision;
			if(resetHistory) {
				_historyRevision = historyRevision;
				_awaitFreshFrameAfterReset = true; _resetAtSerial = _uploadedSerial;
			}
			lock(_frameLock) {
				width = _width; height = _height; serial = _frameSerial;
				if(width < 1 || height < 1) return;
				// Clear on the reset repaint and on the first new emulated frame.
				// Intermediate paused repaints reuse the cleared history/native output.
				if(_awaitFreshFrameAfterReset && (resetHistory || serial != _resetAtSerial)) {
					resetHistory = true; _feedbackReady = false; ClearInputHistory(); _slangHistoryRevision = -1;
					if(serial != _resetAtSerial) _awaitFreshFrameAfterReset = false;
				}
				if(_uploadedSerial != serial) {
					bool resizedInput = _textureWidth != width || _textureHeight != height;
					if(resizedInput && _inputHistory.Count > 0) ResizeInputHistory(width, height);
					else if(!resetHistory && _uploadedSerial >= 0 && _inputHistory.Count > 0) RotateInputHistory();
					gl.ActiveTexture(Texture0); gl.BindTexture(Texture2D, _sourceTexture);
					fixed(uint* pixels = _pixels) {
						if(_textureWidth != width || _textureHeight != height) {
							gl.TexImage2D(Texture2D, 0, Rgba8, width, height, 0, Rgba, UnsignedByte, (IntPtr)pixels);
							_textureWidth = width; _textureHeight = height; _feedbackReady = false;
						} else _extra.TexSubImage(Texture2D, 0, 0, 0, width, height, Rgba, UnsignedByte, (IntPtr)pixels);
					}
					TextureOptions(false, "clamp_to_edge"); _uploadedSerial = serial;
				}
			}
			if(_revision != settings.Revision) {
				_revision = settings.Revision;
				try { LoadPipeline(width, height, viewW, viewH, settings); }
				catch(Exception ex) {
					for(int n = 0; n < 32 && gl.GetError() != 0; n++) { }
					ShaderRuntime.Report("셰이더 적용 실패 · 이전 화면 설정 유지: " + ex.Message);
				}
			}
			if(_preset == null) { SetPresenting(false); return; }
			gl.BindVertexArray(_vertexArray);
			if(_slang != null) {
				DrawSlang(gl, fb, width, height, viewW, viewH, serial);
				SetPresenting(true);
				return;
			}
			bool resized = AllocateTargets(_passes, _preset.FeedbackPass, width, height, viewW, viewH);
			if(resized || viewW != _viewWidth || viewH != _viewHeight) _feedbackReady = false;
			_viewWidth = viewW; _viewHeight = viewH;
			if(_preset.FeedbackPass >= 0) {
				PassState feedback = _passes[_preset.FeedbackPass];
				if(!_feedbackReady) {
					gl.ClearColor(0,0,0,0); gl.BindFramebuffer(Framebuffer, feedback.History.Fbo); gl.Clear(ColorBuffer);
				} else if(serial != _lastFeedbackSerial) (feedback.Output, feedback.History) = (feedback.History, feedback.Output);
			}
			int texture = _sourceTexture, inputW = width, inputH = height;
			for(int i = 0; i < _passes.Count; i++) {
				PassState p = _passes[i];
				if(!_es) { if(p.Spec.SrgbTarget) gl.Enable(0x8DB9); else gl.Disable(0x8DB9); }
				gl.BindFramebuffer(Framebuffer, p.Output.Fbo); gl.Viewport(0,0,p.Output.Width,p.Output.Height);
				gl.ClearColor(0,0,0,0); gl.Clear(ColorBuffer);
				Draw(p.Program, texture, inputW, inputH, p.Output.Width, p.Output.Height, width, height, serial, i, false);
				texture = p.Output.Texture; inputW = p.Output.Width; inputH = p.Output.Height;
			}
			if(!_es) gl.Disable(0x8DB9);
			gl.BindFramebuffer(Framebuffer, fb); gl.Viewport(0,0,viewW,viewH); gl.ClearColor(0,0,0,1); gl.Clear(ColorBuffer);
			gl.ActiveTexture(Texture0); gl.BindTexture(Texture2D, texture); TextureOptions(false, "clamp_to_edge");
			Draw(_stock, texture, inputW, inputH, viewW, viewH, width, height, serial, -1, true);
			int error = gl.GetError();
			if(error != 0) throw new InvalidOperationException("OpenGL 오류 0x" + error.ToString("X"));
			_lastFeedbackSerial = serial; _feedbackReady = _preset.FeedbackPass >= 0;
			SetPresenting(true);
		} catch(Exception ex) { SetPresenting(false); _feedbackReady = false; ShaderRuntime.Report("셰이더 출력 실패 · 원본 화면으로 복구: " + ex.Message); }
		finally {
			if(_extra != null) for(int i = 0; i < _maxTextureUnits; i++) _extra.BindSampler(i, 0);
			if(!_es) gl.Disable(0x8DB9);
			gl.ActiveTexture(Texture0); gl.BindFramebuffer(Framebuffer, fb); gl.UseProgram(0); if(_vertexArray != 0) gl.BindVertexArray(0);
		}
	}

	private ProgramState Compile(string source)
	{
		GlInterface gl = _gl!;
		int vertex = 0, fragment = 0, program = 0;
		try {
			vertex = gl.CreateShader(0x8B31); fragment = gl.CreateShader(0x8B30);
			string? error = gl.CompileShaderAndGetError(vertex, ShaderPreset.StageSource(source, true, _es));
			if(error != null) throw new InvalidDataException("정점 셰이더: " + error);
			error = gl.CompileShaderAndGetError(fragment, ShaderPreset.StageSource(source, false, _es));
			if(error != null) throw new InvalidDataException("픽셀 셰이더: " + error);
			program = gl.CreateProgram(); gl.AttachShader(program, vertex); gl.AttachShader(program, fragment);
			error = gl.LinkProgramAndGetError(program);
			if(error != null) throw new InvalidDataException("셰이더 연결: " + error);
			return new() { Id = program };
		} catch { if(program != 0) gl.DeleteProgram(program); throw; }
		finally { if(vertex != 0) gl.DeleteShader(vertex); if(fragment != 0) gl.DeleteShader(fragment); }
	}

	private void LoadPipeline(int width, int height, int viewW, int viewH, RequestedSettings settings)
	{
		ShaderPreset next = ShaderPreset.Load(settings.Path, settings.Parameters);
		if(next.IsSlang) { LoadSlang(next, width, height, viewW, viewH); return; }
		List<PassState> candidate = new();
		List<LutState> luts = new();
		List<Target> history = new();
		try {
			long lutBytes = 0;
			foreach(ShaderLut spec in next.Textures) {
				ValidateWrap(spec.Wrap);
				ShaderImage.Pixels pixels = ShaderImage.Load(spec.File, _maxTexture);
				lutBytes += (long)pixels.Width * pixels.Height * 4 * (spec.Mipmap ? 2 : 1);
				if(lutBytes > 256L * 1024 * 1024) throw new InvalidDataException("보조 이미지가 256 MiB 제한을 초과했습니다.");
				LutState lut = new() { Spec = spec, Image = new() { Width = pixels.Width, Height = pixels.Height } };
				luts.Add(lut); lut.Image.Texture = _gl!.GenTexture();
				_gl.ActiveTexture(Texture0); _gl.BindTexture(Texture2D, lut.Image.Texture);
				fixed(byte* data = pixels.Rgba) _gl.TexImage2D(Texture2D, 0, Rgba8, pixels.Width, pixels.Height, 0, Rgba, UnsignedByte, (IntPtr)data);
				TextureOptions(spec.Linear, spec.Wrap, spec.Mipmap);
				if(spec.Mipmap) _extra!.GenerateMipmap(Texture2D);
				if(_gl.GetError() != 0) throw new InvalidDataException("보조 이미지를 GPU에 올릴 수 없습니다: " + spec.File);
			}
			for(int i = 0; i < next.Passes.Count; i++) {
				ShaderPass spec = next.Passes[i];
				ValidateWrap(spec.Wrap);
				ProgramState program;
				string aliases = string.Join("\n", next.Passes.Where(p => p.Alias.Length > 0).Select(p => "#define " + p.Alias + "_ALIAS 1")) + "\n";
				try { program = Compile(aliases + spec.Source); }
				catch(Exception ex) { throw new InvalidDataException("패스 " + (i + 1) + " · " + Path.GetFileName(spec.File) + ": " + ex.Message, ex); }
				PassState pass = new() { Spec = spec, Program = program }; candidate.Add(pass);
				ValidateSamplers(pass, next, i);
			}
			AllocateTargets(candidate, next.FeedbackPass, width, height, viewW, viewH);
			history = CreateInputHistory(candidate.Max(p => p.Program.HistoryCount), width, height);
		} catch { DestroyPasses(candidate); DestroyLuts(luts); DestroyHistory(history); throw; }
		DestroySlang(); DestroyPasses(_passes); _passes = candidate; _preset = next;
		DestroyLuts(_luts); _luts = luts;
		DestroyHistory(_inputHistory); _inputHistory = history;
		_values = new(next.Values); _feedbackReady = false; _lastFeedbackSerial = -1;
		ShaderRuntime.Report("GPU GLSL " + next.Passes.Count + "패스 · " + Path.GetFileName(next.PathName) + (next.FeedbackPass >= 0 ? " · 잔광 지원" : "") + (luts.Count > 0 ? " · 보조 이미지 " + luts.Count + "개" : "") + (history.Count > 0 ? " · 이전 프레임 " + history.Count + "장" : ""));
	}

	private void LoadSlang(ShaderPreset preset, int width, int height, int viewW, int viewH)
	{
		SlangShader? candidate = null;
		Target output = new();
		try {
			output = CreateTarget(viewW, viewH, false);
			_gl!.TexParameteri(Texture2D, 0x813D, 0);
			candidate = new SlangShader(_gl!, preset);
			PrepareSlangInput(width, height);
			candidate.Render(_uploadedSerial, _sourceTexture, width, height, output.Texture, viewW, viewH, true);
			int error = _gl!.GetError();
			if(error != 0) throw new InvalidDataException("Slang 첫 화면 출력 오류 0x" + error.ToString("X"));
		} catch { candidate?.Dispose(); DestroyTarget(output); throw; }
		DestroySlang(); DestroyPasses(_passes); DestroyLuts(_luts); DestroyHistory(_inputHistory);
		_slang = candidate; _slangOutput = output; _preset = preset; _values = new(preset.Values);
		_slangSerial = _uploadedSerial; _slangInputWidth = width; _slangInputHeight = height; _slangHistoryRevision = _historyRevision;
		_feedbackReady = false;
		ShaderRuntime.Report("GPU Slang " + candidate.PassCount + "패스 · " + Path.GetFileName(preset.PathName));
	}
	private void DrawSlang(GlInterface gl, int framebuffer, int width, int height, int viewW, int viewH, long serial)
	{
		bool resized = _slangOutput.Width != viewW || _slangOutput.Height != viewH;
		bool reset = _slangInputWidth != width || _slangInputHeight != height || _slangHistoryRevision != _historyRevision;
		if(reset) {
			// librashader's clear_history does not clear all pass feedback surfaces.
			// Recreate at game/state changes so another game's pixels cannot survive.
			LoadSlang(_preset!, width, height, viewW, viewH);
			resized = false; reset = false;
		}
		if(_slangSerial != serial || resized || reset) {
			Target output = resized ? CreateTarget(viewW, viewH, false) : _slangOutput;
			try {
				gl.ActiveTexture(Texture0); gl.BindTexture(Texture2D, output.Texture); gl.TexParameteri(Texture2D, 0x813D, 0);
				PrepareSlangInput(width, height);
				_slang!.Render(serial, _sourceTexture, width, height, output.Texture, viewW, viewH, reset || resized);
				int error = gl.GetError();
				if(error != 0) throw new InvalidDataException("Slang 화면 출력 오류 0x" + error.ToString("X"));
			} catch { if(resized) DestroyTarget(output); throw; }
			if(resized) { DestroyTarget(_slangOutput); _slangOutput = output; }
			_slangSerial = serial; _slangInputWidth = width; _slangInputHeight = height; _slangHistoryRevision = _historyRevision;
		}
		// librashader owns GL state during its frame. Restore our presentation state.
		gl.BindVertexArray(_vertexArray); gl.Disable(0x0B71); gl.Disable(0x0BE2); gl.Disable(0x0B44); gl.Disable(0x0C11);
		if(!_es) gl.Disable(0x8DB9);
		_viewWidth = viewW; _viewHeight = viewH;
		gl.BindFramebuffer(Framebuffer, framebuffer); gl.Viewport(0,0,viewW,viewH); gl.ClearColor(0,0,0,1); gl.Clear(ColorBuffer);
		Draw(_stock!, _slangOutput.Texture, viewW, viewH, viewW, viewH, width, height, serial, -1, true);
		int presentError = gl.GetError();
		if(presentError != 0) throw new InvalidDataException("Slang 최종 화면 출력 오류 0x" + presentError.ToString("X"));
	}
	private void PrepareSlangInput(int width, int height)
	{
		// Native sampler objects may request mipmapped filtering even when a pass
		// has no explicit mipmap_input. A mutable level-0-only texture then samples
		// black without a GL error. Supply a complete, current mip chain.
		_gl!.ActiveTexture(Texture0); _gl.BindTexture(Texture2D, _sourceTexture);
		_gl.TexParameteri(Texture2D, 0x813D, (int)Math.Floor(Math.Log2(Math.Max(width, height))));
		_extra!.GenerateMipmap(Texture2D);
		// librashader skips bindings for history images that do not exist yet.
		// Do not let these samplers read a texture left by another pass or the host.
		for(int unit = 0; unit < _maxCombinedTextureUnits; unit++) {
			_gl.ActiveTexture(Texture0 + unit); _gl.BindTexture(Texture2D, 0);
			_extra.BindSampler(unit, 0);
		}
		_gl.ActiveTexture(Texture0);
	}
	private void DestroySlang()
	{
		_slang?.Dispose(); _slang = null;
		DestroyTarget(_slangOutput); _slangOutput = new(); _slangSerial = -1;
	}

	private void ValidateWrap(string wrap)
	{
		if(wrap == "clamp_to_border" && !_borderClamp) throw new InvalidDataException("이 GPU 출력 경로는 검은 테두리 샘플링(clamp_to_border)을 지원하지 않습니다.");
	}
	private bool HasExtension(string extension)
	{
		_extra!.GetInteger(0x821D, out int count);
		for(int i = 0; i < count; i++) if(Marshal.PtrToStringAnsi(_extra.GetStringIndexed(0x1F03, i)) == extension) return true;
		return false;
	}

	private void ValidateSamplers(PassState pass, ShaderPreset preset, int index)
	{
		int count; _gl!.GetProgramiv(pass.Program.Id, 0x8B86, &count);
		HashSet<int> inputs = new(); byte[] buffer = new byte[1024];
		for(int i = 0; i < count; i++) {
			int length, size, type;
			fixed(byte* ptr = buffer) _extra!.GetActiveUniform(pass.Program.Id, i, buffer.Length, out length, out size, out type, (IntPtr)ptr);
			string name = Encoding.UTF8.GetString(buffer, 0, length);
			Match previous = Regex.Match(name, "^Prev([0-6]?)(Texture|InputSize|TextureSize|Size)$");
			if(previous.Success) pass.Program.HistoryCount = Math.Max(pass.Program.HistoryCount, previous.Groups[1].Value.Length == 0 ? 1 : int.Parse(previous.Groups[1].Value) + 1);
			if(type == 0x8B5E) {
				int source = -4;
				if(name is "Texture" or "Source" or "rubyTexture") source = SourceInput;
				if(name is "OrigTexture" or "OriginalTexture" or "Original" || name == "PassPrev" + (index + 1) + "Texture") source = OriginalInput;
				if(name is "FeedbackTexture" or "Feedback") source = preset.FeedbackPass >= 0 ? FeedbackInput : -4;
				if(previous.Success && previous.Groups[2].Value == "Texture") source = HistoryInput - (previous.Groups[1].Value.Length == 0 ? 0 : int.Parse(previous.Groups[1].Value));
				for(int j = 0; j < index; j++) {
					string alias = preset.Passes[j].Alias;
					if(name == "Pass" + (j + 1) + "Texture" || name == "PassPrev" + (index - j) + "Texture" || alias.Length > 0 && (name == alias || name == alias + "Texture")) source = j;
				}
				for(int j = 0; j < preset.Textures.Count; j++) if(name == preset.Textures[j].Name) source = LutInput + j;
				if(source == -4 || size != 1) throw new InvalidDataException("지원하지 않는 텍스처 입력: " + name);
				pass.Program.Samplers.Add((Uniform(pass.Program, name), source));
				inputs.Add(source);
			} else if(type >= 0x8B5D && type <= 0x8B64 || type >= 0x8DC0 && type <= 0x8DD8) throw new InvalidDataException("sampler2D 외의 샘플러는 지원하지 않습니다: " + name);
		}
		if(inputs.Count > _maxTextureUnits) throw new InvalidDataException("GPU의 동시 텍스처 입력 한계를 초과했습니다.");
	}

	private int Uniform(ProgramState p, string name)
	{
		if(!p.Uniforms.TryGetValue(name, out int loc)) p.Uniforms[name] = loc = _gl!.GetUniformLocationString(p.Id, name);
		return loc;
	}
	private int Attribute(ProgramState p, string name)
	{
		if(!p.Attributes.TryGetValue(name, out int loc)) p.Attributes[name] = loc = _gl!.GetAttribLocationString(p.Id, name);
		return loc;
	}
	private void UniformInt(ProgramState p, string name, int value) { int loc = Uniform(p,name); if(loc >= 0) _extra!.Uniform1i(loc,value); }
	private void Uniform2(ProgramState p, string name, int w, int h) { int loc = Uniform(p,name); if(loc >= 0) _extra!.Uniform2f(loc,w,h); }
	private void UniformSize(ProgramState p, string name, int w, int h) { int loc = Uniform(p,name); if(loc >= 0) _extra!.Uniform4f(loc,w,h,1.0f/w,1.0f/h); }
	private void TextureSizes(ProgramState p, string prefix, int w, int h) { Uniform2(p,prefix+"InputSize",w,h); Uniform2(p,prefix+"TextureSize",w,h); UniformSize(p,prefix+"Size",w,h); }

	private static int WrapMode(string wrap) => wrap switch { "repeat" => 0x2901, "mirrored_repeat" => 0x8370, "clamp_to_border" => 0x812D, _ => 0x812F };
	private static int MinFilter(bool linear, bool mipmap) => mipmap ? (linear ? 0x2703 : 0x2700) : (linear ? 0x2601 : 0x2600);
	private void TextureOptions(bool linear, string wrap, bool mipmap = false)
	{
		GlInterface gl = _gl!;
		gl.TexParameteri(Texture2D, 0x2801, MinFilter(linear, mipmap)); gl.TexParameteri(Texture2D, 0x2800, linear ? 0x2601 : 0x2600);
		int mode = WrapMode(wrap);
		gl.TexParameteri(Texture2D,0x2802,mode); gl.TexParameteri(Texture2D,0x2803,mode);
	}
	private int GetSampler(bool linear, string wrap, bool mipmap)
	{
		var key = (linear, wrap, mipmap);
		if(_samplers.TryGetValue(key, out int sampler)) return sampler;
		_extra!.GenSamplers(1, &sampler);
		_extra.SamplerParameter(sampler, 0x2801, MinFilter(linear, mipmap));
		_extra.SamplerParameter(sampler, 0x2800, linear ? 0x2601 : 0x2600);
		_extra.SamplerParameter(sampler, 0x2802, WrapMode(wrap)); _extra.SamplerParameter(sampler, 0x2803, WrapMode(wrap));
		_samplers[key] = sampler;
		return sampler;
	}

	private void Draw(ProgramState program, int texture, int iw, int ih, int ow, int oh, int originalW, int originalH, long serial, int passIndex, bool flip)
	{
		GlInterface gl = _gl!; GlExtras extra = _extra!;
		gl.UseProgram(program.Id);
		int loc = Uniform(program,"MVPMatrix"); if(loc >= 0) fixed(float* matrix = Matrix) gl.UniformMatrix4fv(loc,1,false,matrix);
		if(passIndex >= 0) {
			Dictionary<(int Texture, bool Linear, string Wrap, bool Mipmap), int> units = new();
			foreach(var sampler in program.Samplers) {
				int tex;
				bool linear, mipmap; string wrap;
				if(sampler.Source >= LutInput) {
					LutState lut = _luts[sampler.Source - LutInput]; tex = lut.Image.Texture;
					linear = lut.Spec.Linear; mipmap = lut.Spec.Mipmap; wrap = lut.Spec.Wrap;
				} else {
					int producer = sampler.Source == SourceInput ? passIndex - 1 : sampler.Source;
					if(sampler.Source == FeedbackInput) producer = _preset!.FeedbackPass;
					tex = sampler.Source switch {
						SourceInput => texture, OriginalInput => _sourceTexture,
						FeedbackInput => _passes[_preset!.FeedbackPass].History.Texture,
						<= HistoryInput => _inputHistory[HistoryInput - sampler.Source].Texture,
						_ => _passes[sampler.Source].Output.Texture
					};
					int consumer = producer < -1 ? 0 : producer + 1;
					ShaderPass? filter = consumer >= 0 && consumer < _passes.Count ? _passes[consumer].Spec : null;
					linear = filter?.Linear ?? false; mipmap = filter?.MipmapInput ?? false; wrap = filter?.Wrap ?? "clamp_to_edge";
				}
				var key = (tex, linear, wrap, mipmap);
				if(!units.TryGetValue(key, out int unit)) {
					unit = units.Count;
					if(unit >= _maxTextureUnits) throw new InvalidDataException("GPU의 동시 텍스처 입력 한계를 초과했습니다.");
					units[key] = unit; gl.ActiveTexture(Texture0 + unit); gl.BindTexture(Texture2D,tex);
					if(mipmap && sampler.Source < LutInput) { gl.TexParameteri(Texture2D, 0x813D, 1000); extra.GenerateMipmap(Texture2D); }
					extra.BindSampler(unit, GetSampler(linear, wrap, mipmap));
				}
				extra.Uniform1i(sampler.Location,unit);
			}
		} else { gl.ActiveTexture(Texture0); gl.BindTexture(Texture2D,texture); extra.BindSampler(0, GetSampler(false, "clamp_to_edge", false)); UniformInt(program,"Texture",0); }
		Uniform2(program,"InputSize",iw,ih); Uniform2(program,"TextureSize",iw,ih); Uniform2(program,"OutputSize",ow,oh);
		Uniform2(program,"rubyInputSize",iw,ih); Uniform2(program,"rubyTextureSize",iw,ih); Uniform2(program,"rubyOutputSize",ow,oh);
		Uniform2(program,"FinalViewportSize",_viewWidth,_viewHeight);
		int frame = (int)(serial & 0x7FFFFFFF); if(passIndex >= 0 && _passes[passIndex].Spec.FrameMod > 0) frame %= _passes[passIndex].Spec.FrameMod;
		UniformInt(program,"FrameCount",frame); UniformInt(program,"FrameDirection",1);
		UniformSize(program,"SourceSize",iw,ih); UniformSize(program,"KoOriginalSize",originalW,originalH); UniformSize(program,"KoOutputSize",ow,oh);
		TextureSizes(program,"Orig",originalW,originalH); TextureSizes(program,"Original",originalW,originalH);
		if(passIndex >= 0) TextureSizes(program,"PassPrev" + (passIndex + 1),originalW,originalH);
		for(int i = 0; i < _inputHistory.Count; i++) { Target prev = _inputHistory[i]; TextureSizes(program, i == 0 ? "Prev" : "Prev" + i,prev.Width,prev.Height); }
		foreach(LutState lut in _luts) TextureSizes(program, lut.Spec.Name, lut.Image.Width, lut.Image.Height);
		if(_preset!.FeedbackPass >= 0) { Target target = _passes[_preset.FeedbackPass].History; TextureSizes(program,"Feedback",target.Width,target.Height); }
		for(int i = 0; i < passIndex; i++) {
			PassState p = _passes[i]; TextureSizes(program,"Pass"+(i+1),p.Output.Width,p.Output.Height); TextureSizes(program,"PassPrev"+(passIndex-i),p.Output.Width,p.Output.Height);
			if(p.Spec.Alias.Length > 0) TextureSizes(program,p.Spec.Alias,p.Output.Width,p.Output.Height);
		}
		if(passIndex >= 0) foreach(var parameter in _values) { loc = Uniform(program,parameter.Key); if(loc >= 0) gl.Uniform1f(loc,parameter.Value); }
		gl.BindBuffer(0x8892,_vertexBuffer);
		float[] quad = flip ? FlippedQuad : NormalQuad;
		fixed(float* ptr = quad) gl.BufferData(0x8892,(IntPtr)(quad.Length*sizeof(float)),(IntPtr)ptr,0x88E0);
		List<int> enabled = new();
		loc = Attribute(program,"VertexCoord"); if(loc >= 0) { gl.EnableVertexAttribArray(loc); gl.VertexAttribPointer(loc,4,Float,0,24,IntPtr.Zero); enabled.Add(loc); }
		List<string> names = new() { "TexCoord", "OrigTexCoord", "OriginalTexCoord", "FeedbackTexCoord", "LUTTexCoord", "rubyTexCoord" };
		if(passIndex >= 0) names.Add("PassPrev" + (passIndex + 1) + "TexCoord");
		for(int i = 0; i < 7; i++) names.Add((i == 0 ? "Prev" : "Prev" + i) + "TexCoord");
		for(int i=0;i<passIndex;i++) { names.Add("Pass"+(i+1)+"TexCoord"); names.Add("PassPrev"+(passIndex-i)+"TexCoord"); if(_passes[i].Spec.Alias.Length>0) names.Add(_passes[i].Spec.Alias+"TexCoord"); }
		foreach(string name in names) { loc = Attribute(program,name); if(loc>=0) { gl.EnableVertexAttribArray(loc); gl.VertexAttribPointer(loc,2,Float,0,24,(IntPtr)16); enabled.Add(loc); } }
		loc = Attribute(program,"Color"); if(loc>=0) { extra.DisableVertexAttribute(loc); extra.VertexAttribute4f(loc,1,1,1,1); }
		loc = Attribute(program,"COLOR"); if(loc>=0) { extra.DisableVertexAttribute(loc); extra.VertexAttribute4f(loc,1,1,1,1); }
		gl.DrawArrays(0x0005,0,(IntPtr)4);
		foreach(int attribute in enabled) extra.DisableVertexAttribute(attribute);
	}

	private int Scaled(double scale, string type, int source, int viewport, int original)
	{
		double value = scale * (type == "source" ? source : type == "viewport" ? viewport : type == "original" ? original : 1);
		if(value < 1 || value > _maxTexture || !double.IsFinite(value)) throw new InvalidDataException("셰이더 출력 크기가 GPU 한계를 초과했습니다.");
		return (int)Math.Round(value);
	}
	private Target CreateTarget(int width, int height, bool floating, bool srgb = false)
	{
		GlInterface gl = _gl!; Target t = new() { Width=width,Height=height };
		try {
			t.Texture=gl.GenTexture(); t.Fbo=gl.GenFramebuffer();
			gl.ActiveTexture(Texture0); gl.BindTexture(Texture2D,t.Texture);
			gl.TexImage2D(Texture2D,0,srgb?Srgb8Alpha8:floating?Rgba16f:Rgba8,width,height,0,Rgba,floating&&!srgb?Float:UnsignedByte,IntPtr.Zero);
			TextureOptions(false,"clamp_to_edge"); gl.BindFramebuffer(Framebuffer,t.Fbo); gl.FramebufferTexture2D(Framebuffer,ColorAttachment,Texture2D,t.Texture,0);
			if(gl.CheckFramebufferStatus(Framebuffer)!=Complete || gl.GetError()!=0) throw new InvalidOperationException(srgb?"GPU가 sRGB 셰이더 프레임버퍼를 지원하지 않습니다.":floating?"GPU가 RGBA16F 셰이더 프레임버퍼를 지원하지 않습니다.":"셰이더 프레임버퍼를 만들 수 없습니다.");
			gl.ClearColor(0,0,0,0); gl.Clear(ColorBuffer); return t;
		} catch { DestroyTarget(t); throw; }
	}
	private bool AllocateTargets(List<PassState> passes, int feedback, int width, int height, int viewW, int viewH)
	{
		int originalW = width, originalH = height;
		long bytes=0; List<(int Index, Target Output, Target History)> pending = new();
		try {
			for(int i=0;i<passes.Count;i++) {
				PassState p=passes[i]; int w=Scaled(p.Spec.ScaleX,p.Spec.ScaleTypeX,width,viewW,originalW), h=Scaled(p.Spec.ScaleY,p.Spec.ScaleTypeY,height,viewH,originalH);
				bytes += (long)w*h*(p.Spec.FloatTarget?8:4)*(i==feedback?2:1);
				if(bytes>512L*1024*1024) throw new InvalidDataException("셰이더 프레임버퍼가 512 MiB 제한을 초과했습니다.");
				if(p.Output.Width!=w || p.Output.Height!=h || p.Output.Texture==0) {
					Target output=CreateTarget(w,h,p.Spec.FloatTarget,p.Spec.SrgbTarget); Target history=new();
					try { if(i==feedback) history=CreateTarget(w,h,p.Spec.FloatTarget,p.Spec.SrgbTarget); } catch { DestroyTarget(output); throw; }
					pending.Add((i,output,history));
				}
				width=w;height=h;
			}
		} catch { foreach(var next in pending) { DestroyTarget(next.Output); DestroyTarget(next.History); } throw; }
		foreach(var next in pending) { PassState p=passes[next.Index]; DestroyTarget(p.Output); DestroyTarget(p.History); p.Output=next.Output;p.History=next.History; }
		return pending.Count>0;
	}
	private List<Target> CreateInputHistory(int count, int width, int height)
	{
		if(count < 0 || count > 7 || (long)count * width * height * 4 > 256L * 1024 * 1024) throw new InvalidDataException("이전 프레임 기록이 7장 또는 256 MiB 제한을 초과했습니다.");
		List<Target> result = new();
		try { for(int i = 0; i < count; i++) result.Add(CreateTarget(width, height, false)); return result; }
		catch { DestroyHistory(result); throw; }
	}
	private void ClearInputHistory()
	{
		if(_gl == null) return;
		_gl.ClearColor(0,0,0,0);
		foreach(Target history in _inputHistory) { _gl.BindFramebuffer(Framebuffer, history.Fbo); _gl.Clear(ColorBuffer); }
	}
	private void ResizeInputHistory(int width, int height)
	{
		List<Target> history = CreateInputHistory(_inputHistory.Count, width, height);
		DestroyHistory(_inputHistory); _inputHistory = history;
	}
	private void RotateInputHistory()
	{
		Target recycled = _inputHistory[^1];
		_inputHistory.RemoveAt(_inputHistory.Count - 1);
		(recycled.Texture, _sourceTexture) = (_sourceTexture, recycled.Texture);
		_gl!.BindFramebuffer(Framebuffer, recycled.Fbo);
		_gl.FramebufferTexture2D(Framebuffer, ColorAttachment, Texture2D, recycled.Texture, 0);
		_inputHistory.Insert(0, recycled);
	}
	private void DestroyHistory(List<Target> history) { foreach(Target target in history) DestroyTarget(target); history.Clear(); }
	private void DestroyLuts(List<LutState> luts) { foreach(LutState lut in luts) DestroyTarget(lut.Image); luts.Clear(); }
	private void DestroyTarget(Target target)
	{
		if(_gl == null) return;
		int texture=target.Texture; if(texture!=0) _gl.DeleteTextures(1,&texture);
		if(target.Fbo!=0) _gl.DeleteFramebuffer(target.Fbo);
		target.Texture=target.Fbo=target.Width=target.Height=0;
	}
	private void DestroyPasses(List<PassState> passes)
	{
		foreach(PassState p in passes) { if(_gl!=null && p.Program.Id!=0) _gl.DeleteProgram(p.Program.Id); DestroyTarget(p.Output);DestroyTarget(p.History); }
		passes.Clear();
	}

	private sealed class GlExtras
	{
		[UnmanagedFunctionPointer(CallingConvention.Winapi)] public delegate void IntegerDelegate(int name,out int value);
		[UnmanagedFunctionPointer(CallingConvention.Winapi)] public delegate void UniformIntDelegate(int location,int value);
		[UnmanagedFunctionPointer(CallingConvention.Winapi)] public delegate void Uniform2Delegate(int location,float x,float y);
		[UnmanagedFunctionPointer(CallingConvention.Winapi)] public delegate void Uniform4Delegate(int location,float x,float y,float z,float w);
		[UnmanagedFunctionPointer(CallingConvention.Winapi)] public delegate void ActiveUniformDelegate(int program,int index,int maxLength,out int length,out int size,out int type,IntPtr name);
		[UnmanagedFunctionPointer(CallingConvention.Winapi)] public delegate void TexSubDelegate(int target,int level,int x,int y,int width,int height,int format,int type,IntPtr data);
		[UnmanagedFunctionPointer(CallingConvention.Winapi)] public delegate void AttributeDelegate(int index);
		[UnmanagedFunctionPointer(CallingConvention.Winapi)] public delegate IntPtr StringIndexedDelegate(int name, int index);
		[UnmanagedFunctionPointer(CallingConvention.Winapi)] public delegate void ObjectListDelegate(int count, int* objects);
		[UnmanagedFunctionPointer(CallingConvention.Winapi)] public delegate void BindSamplerDelegate(int unit, int sampler);
		[UnmanagedFunctionPointer(CallingConvention.Winapi)] public delegate void SamplerParameterDelegate(int sampler, int name, int value);
		public IntegerDelegate GetInteger;
		public UniformIntDelegate Uniform1i;
		public Uniform2Delegate Uniform2f;
		public Uniform4Delegate Uniform4f;
		public ActiveUniformDelegate GetActiveUniform;
		public TexSubDelegate TexSubImage;
		public AttributeDelegate DisableVertexAttribute;
		public Uniform4Delegate VertexAttribute4f;
		public StringIndexedDelegate GetStringIndexed;
		public AttributeDelegate GenerateMipmap;
		public ObjectListDelegate GenSamplers, DeleteSamplers;
		public BindSamplerDelegate BindSampler;
		public SamplerParameterDelegate SamplerParameter;
		public GlExtras(GlInterface gl)
		{
			T Load<T>(string name) where T:Delegate { IntPtr ptr=gl.GetProcAddress(name); if(ptr==IntPtr.Zero) throw new InvalidOperationException("OpenGL 함수 없음: "+name); return Marshal.GetDelegateForFunctionPointer<T>(ptr); }
			GetInteger=Load<IntegerDelegate>("glGetIntegerv");Uniform1i=Load<UniformIntDelegate>("glUniform1i");Uniform2f=Load<Uniform2Delegate>("glUniform2f");Uniform4f=Load<Uniform4Delegate>("glUniform4f");
			GetActiveUniform=Load<ActiveUniformDelegate>("glGetActiveUniform");TexSubImage=Load<TexSubDelegate>("glTexSubImage2D");DisableVertexAttribute=Load<AttributeDelegate>("glDisableVertexAttribArray");VertexAttribute4f=Load<Uniform4Delegate>("glVertexAttrib4f");
			GetStringIndexed=Load<StringIndexedDelegate>("glGetStringi"); GenerateMipmap=Load<AttributeDelegate>("glGenerateMipmap");
			GenSamplers=Load<ObjectListDelegate>("glGenSamplers"); DeleteSamplers=Load<ObjectListDelegate>("glDeleteSamplers");
			BindSampler=Load<BindSamplerDelegate>("glBindSampler"); SamplerParameter=Load<SamplerParameterDelegate>("glSamplerParameteri");
		}
	}
}
