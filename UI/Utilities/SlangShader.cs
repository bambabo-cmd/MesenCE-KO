// Native RetroArch Slang support via librashader's stable C ABI.
// Mesen KO, 2026-11-23. GPL-3.0-or-later.
// librashader implementation: MPL-2.0 (GPL-3.0-compatible); its C API headers are separately MIT licensed.
using Avalonia.OpenGL;
using Mesen.Config;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Mesen.Utilities;

/// <summary>A Slang chain belongs to the GL context/thread that created it. Dispose while that context is current.</summary>
public sealed unsafe class SlangShader : IDisposable
{
	private const uint Rgba8 = 0x8058;
	// The API 2 prefix works on newer API releases, including the bundled API 5 library.
	private const nuint OptionsVersion = 2;
	private static readonly Lazy<NativeApi> Native = new(() => new NativeApi());
	private static readonly object CacheLock = new();
	private readonly NativeApi _api;
	private readonly GlLoader _loader;
	private readonly int _threadId;
	private IntPtr _chain;
	private bool _hasRendered;
	public int PassCount { get; private set; }
	public static string RuntimeVersion => "librashader ABI " + Native.Value.AbiVersion + " / API " + Native.Value.ApiVersion;

	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	private delegate IntPtr GlLoader(IntPtr name);

	[StructLayout(LayoutKind.Sequential)]
	private struct PresetOptions { public nuint Version; public byte OriginalAspect, FrameTime, Sensors; }
	[StructLayout(LayoutKind.Sequential)]
	private struct ChainOptions { public nuint Version; public ushort GlslVersion; public byte UseDsa, ForceNoMipmaps, DisableCache; }
	[StructLayout(LayoutKind.Sequential)]
	private struct NativeParameter { public IntPtr Name, Description; public float Initial, Minimum, Maximum, Step; }
	[StructLayout(LayoutKind.Sequential)]
	private struct ParameterList { public NativeParameter* Parameters; public ulong Length; }
	[StructLayout(LayoutKind.Sequential)]
	private struct GlImage { public uint Handle, Format, Width, Height; }
	[StructLayout(LayoutKind.Sequential)]
	private struct FrameOptions {
		public nuint Version;
		public byte ClearHistory;
		public int FrameDirection;
		public uint Rotation, TotalSubframes, CurrentSubframe;
		public float AspectRatio, FramesPerSecond;
		public uint FrameTimeDelta, ColorSpace;
		public float BrightnessNits;
		public uint ExpandGamut;
		public fixed float Gyroscope[3];
		public fixed float Accelerometer[3];
		public fixed float AccelerometerRest[3];
	}

	private static byte[] Utf8(string value)
	{
		if(value.Contains('\0')) throw new InvalidDataException("셰이더 경로 또는 이름에 NUL 문자가 있습니다.");
		return Encoding.UTF8.GetBytes(value + '\0');
	}
	private static string PresetPath(string path)
	{
		path = Path.GetFullPath(path);
		if(!File.Exists(path)) throw new FileNotFoundException("Slang 셰이더 파일을 찾을 수 없습니다.", path);
		if(Path.GetExtension(path).Equals(".slangp", StringComparison.OrdinalIgnoreCase)) return path;
		if(!Path.GetExtension(path).Equals(".slang", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException(".slang 또는 .slangp 파일이 필요합니다.");
		string shaderPath = QuotedPath(path);
		string directory = Path.Combine(ConfigManager.HomeFolder, "ShaderCache", "standalone");
		Directory.CreateDirectory(directory);
		string target = Path.Combine(directory, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path))) + ".slangp");
		string contents = "# Generated wrapper for one Slang shader. The source remains unchanged.\nshaders = \"1\"\nshader0 = \"" + shaderPath + "\"\n";
		lock(CacheLock) {
			if(!File.Exists(target) || File.ReadAllText(target) != contents) {
				string temporary = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
				try { File.WriteAllText(temporary, contents, new UTF8Encoding(false)); File.Move(temporary, target, true); }
				finally { if(File.Exists(temporary)) File.Delete(temporary); }
			}
		}
		return target;
	}
	private static string QuotedPath(string path)
	{
		if(path.Contains('"') || path.Contains('\n') || path.Contains('\r')) throw new InvalidDataException("Slang 프리셋 경로에는 따옴표나 줄바꿈을 사용할 수 없습니다.");
		return path.Replace('\\', '/');
	}
	private static IntPtr CreatePreset(NativeApi api, string path)
	{
		IntPtr preset = IntPtr.Zero;
		PresetOptions options = new() { Version = OptionsVersion, OriginalAspect = 1 };
		fixed(byte* filename = Utf8(path)) api.Check(api.PresetCreate(filename, null, &options, &preset));
		if(preset == IntPtr.Zero) throw new InvalidDataException("Slang 프리셋을 초기화하지 못했습니다.");
		return preset;
	}
	private static void FreePreset(NativeApi api, ref IntPtr preset)
	{
		if(preset == IntPtr.Zero) return;
		IntPtr value = preset; preset = IntPtr.Zero;
		api.Discard(api.PresetFree(&value));
	}

	public static ShaderPreset LoadPreset(string path, IReadOnlyDictionary<string,float>? overrides = null)
	{
		path = ShaderPreset.ResolvePath(path);
		string runtimePath = PresetPath(path);
		NativeApi api = Native.Value;
		IntPtr preset = CreatePreset(api, runtimePath);
		ParameterList list = default;
		bool ownsList = false;
		try {
			api.Check(api.PresetParameters(&preset, &list)); ownsList = true;
			if(list.Length > 65536 || list.Length > 0 && list.Parameters == null) throw new InvalidDataException("Slang 매개변수 목록이 올바르지 않습니다.");
			List<ShaderParameter> parameters = new();
			Dictionary<string,float> values = new(StringComparer.Ordinal);
			for(ulong i = 0; i < list.Length; i++) {
				NativeParameter p = list.Parameters[i];
				string name = Marshal.PtrToStringUTF8(p.Name) ?? "";
				if(name.Length == 0 || values.ContainsKey(name)) continue;
				if(!float.IsFinite(p.Initial) || !float.IsFinite(p.Minimum) || !float.IsFinite(p.Maximum) || p.Minimum > p.Maximum) throw new InvalidDataException("Slang 매개변수 범위 오류: " + name);
				float value = p.Initial;
				fixed(byte* parameterName = Utf8(name)) {
					float current = value;
					IntPtr error = api.PresetGetParameter(&preset, parameterName, &current);
					if(error == IntPtr.Zero && float.IsFinite(current)) value = current;
					else api.Discard(error);
				}
				if(overrides != null && overrides.TryGetValue(name, out float changed) && float.IsFinite(changed)) value = changed;
				values[name] = Math.Clamp(value, p.Minimum, p.Maximum);
				parameters.Add(new() { Name = name, Label = Marshal.PtrToStringUTF8(p.Description) ?? name, Default = Math.Clamp(p.Initial, p.Minimum, p.Maximum), Minimum = p.Minimum, Maximum = p.Maximum, Step = float.IsFinite(p.Step) && p.Step > 0 ? p.Step : 1 });
			}
			return ShaderPreset.CreateSlang(path, runtimePath, parameters, values);
		} finally {
			if(ownsList) api.Discard(api.FreeParameters(list));
			FreePreset(api, ref preset);
		}
	}

	public static void SavePreset(ShaderPreset preset, string path, IReadOnlyDictionary<string,float> values)
	{
		path = Path.GetFullPath(path);
		if(!Path.GetExtension(path).Equals(".slangp", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Slang 설정은 .slangp 파일로 저장하세요.");
		StringComparison comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
		if(path.Equals(preset.PathName, comparison)) throw new InvalidDataException("원본 프리셋을 유지하려면 다른 파일 이름으로 저장하세요.");
		string relative = QuotedPath(Path.GetRelativePath(Path.GetDirectoryName(path)!, preset.PathName));
		StringBuilder contents = new("# Mesen KO Slang settings. Keep the referenced shader folder.\n");
		if(Path.GetExtension(preset.PathName).Equals(".slang", StringComparison.OrdinalIgnoreCase)) contents.Append("shaders = \"1\"\nshader0 = \"").Append(relative).AppendLine("\"");
		else contents.Append("#reference \"").Append(relative).AppendLine("\"");
		foreach(ShaderParameter p in preset.Parameters) {
			float value = Math.Clamp(values.TryGetValue(p.Name, out float changed) && float.IsFinite(changed) ? changed : p.Default, p.Minimum, p.Maximum);
			contents.Append(p.Name).Append(" = \"").Append(value.ToString("R", CultureInfo.InvariantCulture)).AppendLine("\"");
		}
		File.WriteAllText(path, contents.ToString(), new UTF8Encoding(false));
	}

	public SlangShader(GlInterface gl, ShaderPreset preset)
	{
		if(!preset.IsSlang) throw new ArgumentException("Slang 프리셋이 필요합니다.", nameof(preset));
		_api = Native.Value;
		_threadId = Environment.CurrentManagedThreadId;
		_loader = name => { try { return gl.GetProcAddress(Marshal.PtrToStringUTF8(name) ?? ""); } catch { return IntPtr.Zero; } };
		IntPtr nativePreset = CreatePreset(_api, preset.RuntimePath);
		IntPtr chain = IntPtr.Zero;
		try {
			foreach(var parameter in preset.Values) {
				fixed(byte* name = Utf8(parameter.Key)) _api.Check(_api.PresetSetParameter(&nativePreset, name, parameter.Value));
			}
			ChainOptions options = new() { Version = OptionsVersion, GlslVersion = gl.ContextInfo.Version.Type == GlProfileType.OpenGLES ? (ushort)300 : (ushort)330, DisableCache = 1 };
			_api.Check(_api.CreateChain(&nativePreset, Marshal.GetFunctionPointerForDelegate(_loader), &options, &chain));
			if(chain == IntPtr.Zero) throw new InvalidDataException("Slang 출력 경로를 초기화하지 못했습니다.");
			// The runtime owns its parameter store after compilation. Apply the effective values there,
			// including overrides supplied by the UI, rather than relying only on the consumed preset.
			foreach(var parameter in preset.Values) {
				fixed(byte* name = Utf8(parameter.Key)) _api.Check(_api.SetChainParameter(&chain, name, parameter.Value));
			}
			uint count = 0;
			_api.Check(_api.GetPassCount(&chain, &count));
			if(count > 256) throw new InvalidDataException("Slang 프리셋의 패스 수가 너무 많습니다.");
			PassCount = (int)count;
			_chain = chain; chain = IntPtr.Zero;
		} finally {
			FreePreset(_api, ref nativePreset);
			if(chain != IntPtr.Zero) _api.Discard(_api.FreeChain(&chain));
			GC.KeepAlive(_loader);
		}
	}

	public void Render(long frame, int inputTexture, int inputWidth, int inputHeight, int outputTexture, int outputWidth, int outputHeight, bool clearHistory)
	{
		EnsureContextThread();
		if(_chain == IntPtr.Zero) throw new ObjectDisposedException(nameof(SlangShader));
		if(inputTexture <= 0 || outputTexture <= 0 || inputWidth < 1 || inputHeight < 1 || outputWidth < 1 || outputHeight < 1) throw new ArgumentOutOfRangeException(nameof(inputTexture));
		GlImage input = new() { Handle = (uint)inputTexture, Format = Rgba8, Width = (uint)inputWidth, Height = (uint)inputHeight };
		GlImage output = new() { Handle = (uint)outputTexture, Format = Rgba8, Width = (uint)outputWidth, Height = (uint)outputHeight };
		// Native history targets are allocated on the first frame. Clearing them before that allocation
		// produces GL_INVALID_FRAMEBUFFER_OPERATION. A fresh chain already has no previous input.
		FrameOptions options = new() { Version = OptionsVersion, ClearHistory = clearHistory && _hasRendered ? (byte)1 : (byte)0, FrameDirection = 1, TotalSubframes = 1, CurrentSubframe = 1, AspectRatio = (float)outputWidth / outputHeight, FramesPerSecond = 60, BrightnessNits = 200 };
		IntPtr chain = _chain;
		_api.Check(_api.RenderChain(&chain, (nuint)Math.Max(0, frame), input, output, null, null, &options));
		_hasRendered = true;
		GC.KeepAlive(_loader);
	}

	private void EnsureContextThread()
	{
		if(Environment.CurrentManagedThreadId != _threadId) throw new InvalidOperationException("Slang 출력은 생성한 그래픽 스레드에서 실행해야 합니다.");
	}
	public void Dispose()
	{
		if(_chain == IntPtr.Zero) return;
		EnsureContextThread();
		IntPtr chain = _chain; _chain = IntPtr.Zero;
		_api.Discard(_api.FreeChain(&chain));
		GC.KeepAlive(_loader);
	}
	// There is no GL context left in OnOpenGlLost. Never run native GL destruction on another context.
	public void AbandonLostContext() => _chain = IntPtr.Zero;

	private sealed class NativeApi
	{
		public nuint AbiVersion { get; }
		public nuint ApiVersion { get; }
		// Deliberately retained for the process lifetime; chain callbacks must never outlive the library.
		private readonly IntPtr _library;
		public readonly delegate* unmanaged[Cdecl]<byte*, void*, PresetOptions*, IntPtr*, IntPtr> PresetCreate;
		public readonly delegate* unmanaged[Cdecl]<IntPtr*, IntPtr> PresetFree;
		public readonly delegate* unmanaged[Cdecl]<IntPtr*, ParameterList*, IntPtr> PresetParameters;
		public readonly delegate* unmanaged[Cdecl]<ParameterList, IntPtr> FreeParameters;
		public readonly delegate* unmanaged[Cdecl]<IntPtr*, byte*, float*, IntPtr> PresetGetParameter;
		public readonly delegate* unmanaged[Cdecl]<IntPtr*, byte*, float, IntPtr> PresetSetParameter;
		public readonly delegate* unmanaged[Cdecl]<IntPtr*, IntPtr, ChainOptions*, IntPtr*, IntPtr> CreateChain;
		public readonly delegate* unmanaged[Cdecl]<IntPtr*, byte*, float, IntPtr> SetChainParameter;
		public readonly delegate* unmanaged[Cdecl]<IntPtr*, nuint, GlImage, GlImage, void*, float*, FrameOptions*, IntPtr> RenderChain;
		public readonly delegate* unmanaged[Cdecl]<IntPtr*, uint*, IntPtr> GetPassCount;
		public readonly delegate* unmanaged[Cdecl]<IntPtr*, IntPtr> FreeChain;
		private readonly delegate* unmanaged[Cdecl]<IntPtr, IntPtr*, int> _errorWrite;
		private readonly delegate* unmanaged[Cdecl]<IntPtr*, int> _errorFree, _stringFree;

		public NativeApi()
		{
			string[] names = OperatingSystem.IsWindows() ? new[] { "librashader.dll" } : OperatingSystem.IsMacOS() ? new[] { "librashader.dylib", "liblibrashader.dylib" } : new[] { "librashader.so", "liblibrashader.so" };
			foreach(string name in names) if(NativeLibrary.TryLoad(Path.Combine(AppContext.BaseDirectory, name), out _library)) break;
			if(_library == IntPtr.Zero) throw new DllNotFoundException("Slang 지원 파일을 찾거나 실행할 수 없습니다. librashader 라이브러리가 포함된 Mesen 전체 압축을 풀어 사용하세요.");
			AbiVersion = ((delegate* unmanaged[Cdecl]<nuint>)Export("libra_instance_abi_version"))();
			ApiVersion = ((delegate* unmanaged[Cdecl]<nuint>)Export("libra_instance_api_version"))();
			if(AbiVersion != 2 || ApiVersion < OptionsVersion) throw new NotSupportedException("Slang 라이브러리 버전이 맞지 않습니다. 이 Mesen과 함께 제공된 librashader를 사용하세요.");
			PresetCreate = (delegate* unmanaged[Cdecl]<byte*, void*, PresetOptions*, IntPtr*, IntPtr>)Export("libra_preset_create_with_options");
			PresetFree = (delegate* unmanaged[Cdecl]<IntPtr*, IntPtr>)Export("libra_preset_free");
			PresetParameters = (delegate* unmanaged[Cdecl]<IntPtr*, ParameterList*, IntPtr>)Export("libra_preset_get_runtime_params");
			FreeParameters = (delegate* unmanaged[Cdecl]<ParameterList, IntPtr>)Export("libra_preset_free_runtime_params");
			PresetGetParameter = (delegate* unmanaged[Cdecl]<IntPtr*, byte*, float*, IntPtr>)Export("libra_preset_get_param");
			PresetSetParameter = (delegate* unmanaged[Cdecl]<IntPtr*, byte*, float, IntPtr>)Export("libra_preset_set_param");
			CreateChain = (delegate* unmanaged[Cdecl]<IntPtr*, IntPtr, ChainOptions*, IntPtr*, IntPtr>)Export("libra_gl_filter_chain_create");
			SetChainParameter = (delegate* unmanaged[Cdecl]<IntPtr*, byte*, float, IntPtr>)Export("libra_gl_filter_chain_set_param");
			RenderChain = (delegate* unmanaged[Cdecl]<IntPtr*, nuint, GlImage, GlImage, void*, float*, FrameOptions*, IntPtr>)Export("libra_gl_filter_chain_frame");
			GetPassCount = (delegate* unmanaged[Cdecl]<IntPtr*, uint*, IntPtr>)Export("libra_gl_filter_chain_get_active_pass_count");
			FreeChain = (delegate* unmanaged[Cdecl]<IntPtr*, IntPtr>)Export("libra_gl_filter_chain_free");
			_errorWrite = (delegate* unmanaged[Cdecl]<IntPtr, IntPtr*, int>)Export("libra_error_write");
			_errorFree = (delegate* unmanaged[Cdecl]<IntPtr*, int>)Export("libra_error_free");
			_stringFree = (delegate* unmanaged[Cdecl]<IntPtr*, int>)Export("libra_error_free_string");
		}
		private IntPtr Export(string name) => NativeLibrary.GetExport(_library, name);
		public void Discard(IntPtr error) { if(error != IntPtr.Zero) _errorFree(&error); }
		public void Check(IntPtr error)
		{
			if(error == IntPtr.Zero) return;
			IntPtr message = IntPtr.Zero;
			try {
				_errorWrite(error, &message);
				throw new InvalidDataException("Slang 셰이더 오류: " + (Marshal.PtrToStringUTF8(message) ?? "알 수 없는 오류"));
			} finally {
				if(message != IntPtr.Zero) _stringFree(&message);
				_errorFree(&error);
			}
		}
	}
}
