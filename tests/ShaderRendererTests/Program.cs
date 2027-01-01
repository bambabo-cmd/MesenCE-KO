using Avalonia;
using Avalonia.OpenGL;
using Mesen.Config;
using Mesen.Controls;
using Mesen.Interop;
using Mesen.Utilities;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;

internal static unsafe class Program
{
	[DllImport("libEGL.so.1")] private static extern IntPtr eglGetPlatformDisplay(int platform,IntPtr native,int[]? attrs);
	[DllImport("libEGL.so.1")] private static extern bool eglInitialize(IntPtr display,out int major,out int minor);
	[DllImport("libEGL.so.1")] private static extern bool eglBindAPI(int api);
	[DllImport("libEGL.so.1")] private static extern bool eglChooseConfig(IntPtr display,int[] attrs,IntPtr[] config,int size,out int count);
	[DllImport("libEGL.so.1")] private static extern IntPtr eglCreatePbufferSurface(IntPtr display,IntPtr config,int[] attrs);
	[DllImport("libEGL.so.1")] private static extern IntPtr eglCreateContext(IntPtr display,IntPtr config,IntPtr share,int[] attrs);
	[DllImport("libEGL.so.1")] private static extern bool eglMakeCurrent(IntPtr display,IntPtr draw,IntPtr read,IntPtr context);
	[DllImport("libEGL.so.1")] private static extern IntPtr eglGetProcAddress([MarshalAs(UnmanagedType.LPStr)]string name);
	[DllImport("libEGL.so.1")] private static extern int eglGetError();
	[UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate void ReadPixels(int x,int y,int w,int h,int format,int type,IntPtr pixels);
	private static readonly List<string> Checks=new();
	private static void Check(bool condition,string description) { if(!condition)throw new Exception("FAIL: "+description);Checks.Add(description);Console.WriteLine("PASS "+description); }
	private static void EglCheck(bool result,string action) { if(!result)throw new Exception(action+" EGL error 0x"+eglGetError().ToString("X")); }
	private static int Main(string[] args)
	{
		string root=Path.GetFullPath(args[0]);bool es=args.Contains("--es");
		string output=Path.Combine(root,"tests","ShaderRendererTests","results",es?"es3":"gl33");Directory.CreateDirectory(output);
		try {
			var presets=Directory.GetFiles(Path.Combine(root,"shaders"),"*.glslp",SearchOption.AllDirectories);
			foreach(string preset in presets)ShaderPreset.Load(preset);
			Check(presets.Length>10,"all bundled GLSLP presets parse ("+presets.Length+")");
			string real=Path.Combine(root,"shaders/real-crt-phosphor/real-crt-phosphor.glslp");
			ShaderPreset parsed=ShaderPreset.Load(real);
			Check(parsed.Passes.Count==14 && parsed.FeedbackPass==6,"Real CRT 14 passes and explicit feedback pass 6");
			string roundtrip=Path.Combine(output,"roundtrip.glslp");parsed.Save(roundtrip,new Dictionary<string,float>(parsed.Values){["CURVATURE"]=0.08f,["AFTERGLOW"]=1});
			ShaderPreset saved=ShaderPreset.Load(roundtrip);
			Check(saved.Passes.Count==14 && saved.Values["CURVATURE"]==0.08f && saved.Values["AFTERGLOW"]==1,"preset parameter/path round trip");
			string bad=Path.Combine(output,"invalid.glslp");File.WriteAllText(bad,"shaders="+(ShaderPreset.MaxPasses+1)+"\n");bool rejected=false;try{ShaderPreset.Load(bad);}catch(InvalidDataException){rejected=true;}Check(rejected,"pass count overflow rejected");
			File.WriteAllText(bad,"shaders=1\nshader0=\"missing.glsl\"\nfeedback_pass=2\n");rejected=false;try{ShaderPreset.Load(bad);}catch(InvalidDataException){rejected=true;}Check(rejected,"invalid feedback rejected before file access");
			File.WriteAllText(bad,"shaders=1\nshader0=\"missing.glsl\"\nfloat_framebuffer16=true\n");rejected=false;try{ShaderPreset.Load(bad);}catch(InvalidDataException){rejected=true;}Check(rejected,"out-of-range pass property rejected");
			IntPtr display=eglGetPlatformDisplay(0x31DD,IntPtr.Zero,null);EglCheck(display!=IntPtr.Zero,"surfaceless display");EglCheck(eglInitialize(display,out _,out _),"initialize");EglCheck(eglBindAPI(es?0x30A0:0x30A2),"bind API");
			IntPtr[] configs=new IntPtr[1];EglCheck(eglChooseConfig(display,new[]{0x3033,1,0x3040,es?0x40:8,0x3024,8,0x3023,8,0x3022,8,0x3021,8,0x3038},configs,1,out int count)&&count>0,"config");
			IntPtr surface=eglCreatePbufferSurface(display,configs[0],new[]{0x3057,640,0x3056,480,0x3038});EglCheck(surface!=IntPtr.Zero,"pbuffer");
			IntPtr context=eglCreateContext(display,configs[0],IntPtr.Zero,es?new[]{0x3098,3,0x3038}:new[]{0x3098,3,0x30FB,3,0x3038});EglCheck(context!=IntPtr.Zero,"context");EglCheck(eglMakeCurrent(display,surface,surface,context),"current");
			GlInterface gl=new(new GlVersion(es?GlProfileType.OpenGLES:GlProfileType.OpenGL,3,es?0:3),eglGetProcAddress);
			Console.WriteLine("GPU="+gl.Renderer+" "+gl.Version);
			ShaderRenderer renderer=new() { Width=640,Height=480 };
			renderer.Measure(new Size(640,480));renderer.Arrange(new Rect(0,0,640,480));
			void Callback(string method,params object[] values) => typeof(ShaderRenderer).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(renderer,values);
			Callback("OnOpenGlInit",gl);
			ShaderRuntime.SettingsChanged+=renderer.RefreshSettings;
			var uniqueShaders=presets.SelectMany(p=>ShaderPreset.Load(p).Passes).DistinctBy(p=>p.File).ToList();
			foreach(ShaderPass pass in uniqueShaders) {
				object compiled=typeof(ShaderRenderer).GetMethod("Compile",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(renderer,new object[]{pass.Source})!;
				gl.DeleteProgram((int)compiled.GetType().GetField("Id")!.GetValue(compiled)!);
			}
			Check(uniqueShaders.Count>14,"all bundled unique GLSL programs compile and link ("+uniqueShaders.Count+")");
			ReadPixels read=Marshal.GetDelegateForFunctionPointer<ReadPixels>(eglGetProcAddress("glReadPixels"));
			uint[] pixels=new uint[256*240];
			for(int y=0;y<240;y++)for(int x=0;x<256;x++)pixels[y*256+x]=0xFF000000u|((uint)(x*255/255)<<16)|((uint)(y*255/239)<<8)|(uint)(((x/16+y/16)%2)*180);
			void Submit() { fixed(uint* ptr=pixels)renderer.SubmitFrame(new SoftwareRendererSurface { FrameBuffer=(IntPtr)ptr,Width=256,Height=240,IsDirty=true }); }
			byte[] Render() { Callback("OnOpenGlRender",gl,0);gl.Finish();byte[] outputBytes=new byte[640*480*4];fixed(byte* ptr=outputBytes)read(0,0,640,480,0x1908,0x1401,(IntPtr)ptr);Check(gl.GetError()==0,"GL state clean after frame");return outputBytes; }
			void Choose(string file,Dictionary<string,float>? values=null) { ConfigManager.Config.Video.ShaderPreset=Path.Combine(root,file);ConfigManager.Config.Video.ShaderParameters=values??new();ShaderRuntime.Apply(); }
			Choose("shaders/sharp.glslp");Submit();byte[] sharp=Render();
			Check(ShaderRuntime.Status.Contains("GPU GLSL 1패스"),"production renderer compiles and presents simple preset");
			Check(sharp.Any(v=>v!=0 && v!=255),"simple output contains picture");
			// Input top-left is blue=0, bottom-left is green=255. ReadPixels starts at bottom-left.
			Check(sharp[1]>240 && sharp[((479*640)*4)+1]<5,"BGRA channel conversion and vertical orientation");
			Choose("shaders/real-crt-phosphor/real-crt-phosphor.glslp");byte[] crt=Render();
			Check(ShaderRuntime.Status.Contains("GPU GLSL 14패스"),"production renderer executes Real CRT 14-pass RGBA16F pipeline");
			Check(!sharp.SequenceEqual(crt),"CRT changes the picture");
			byte[] repaint=Render();Check(crt.SequenceEqual(repaint),"same-frame repaint is deterministic");
			Choose("shaders/real-crt-phosphor/real-crt-phosphor.glslp",new(){["CURVATURE"]=0.08f,["BRIGHT"]=0.9f});byte[] changed=Render();
			Check(!crt.SequenceEqual(changed),"curvature/brightness parameters change GPU output");
			Choose("shaders/mesen-crt-pi.glslp");byte[] pi=Render();Check(ShaderRuntime.Status.Contains("GPU GLSL 1패스"),"CRT-Pi compiles and renders");
			Choose("shaders/real-crt-phosphor/real-crt-phosphor.glslp",new(){["AFTERGLOW"]=1,["AG_TIME"]=100});Submit();byte[] bright=Render();Array.Fill(pixels,0xFF000000u);Submit();byte[] trail=Render();byte[] trailRepaint=Render();
			Check(trail.SequenceEqual(trailRepaint),"feedback does not advance on repaint");
			long energy(byte[] data) { long sum=0;for(int i=0;i<data.Length;i+=4)sum+=data[i]+data[i+1]+data[i+2];return sum; }
			Check(energy(trail)>100000,"feedback retains phosphor afterglow after input turns black");Submit();byte[] decay=Render();Check(energy(decay)<energy(trail),"feedback decays only on a new submitted frame");
			Choose("shaders/does-not-exist.glslp");byte[] retained=Render();Check(ShaderRuntime.Status.Contains("이전 화면 설정 유지"),"failed preset keeps previous pipeline");Check(retained.SequenceEqual(decay),"failed load leaves same-frame picture unchanged");
			ShaderRuntime.ResetHistory();byte[] cleared=Render();Check(energy(cleared)<energy(decay)/10,"game/state reset clears feedback history without advancing source");
			CompatibilityChecks.Run(root,output,pixels,Submit,Render,(file,values)=>Choose(file,values),Check);
			if(args.Contains("--slang")) {
				byte[] ReadNative() {
					object target=typeof(ShaderRenderer).GetField("_slangOutput",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(renderer)!;
					int framebuffer=(int)target.GetType().GetField("Fbo")!.GetValue(target)!;
					int w=(int)target.GetType().GetField("Width")!.GetValue(target)!,h=(int)target.GetType().GetField("Height")!.GetValue(target)!;
					gl.BindFramebuffer(0x8D40,framebuffer);byte[] buffer=new byte[w*h*4];fixed(byte* ptr=buffer)read(0,0,w,h,0x1908,0x1401,(IntPtr)ptr);gl.BindFramebuffer(0x8D40,0);return buffer;
				}
				int mattiasIndex=Array.IndexOf(args,"--slang-mattias");
				SlangChecks.Run(root,output,pixels,Submit,Render,(file,values)=>Choose(file,values),Check,ReadNative,mattiasIndex>=0?args[mattiasIndex+1]:null);
			}
			int externalIndex=Array.IndexOf(args,"--external-root");
			if(externalIndex>=0) {
				string externalRoot=Path.GetFullPath(args[externalIndex+1]);
				for(int y=0;y<240;y++)for(int x=0;x<256;x++)pixels[y*256+x]=0xFF000000u|((uint)x<<16)|((uint)(y*255/239)<<8)|(uint)(((x/16+y/16)%2)*180);
				foreach(string name in new[]{"crt/crt-royale.glslp","crt/crt-easymode-halation.glslp","crt/crt-lottes.glslp","handheld/lcd-grid-v2.glslp","motionblur/mix_frames.glslp","ntsc/ntsc-adaptive.glslp"}) {
					string path=Path.Combine(externalRoot,name);ShaderPreset external=ShaderPreset.Load(path);Choose(path);Submit();Render();Submit();byte[] actual=Render();
					Check(ShaderRuntime.Status.StartsWith("GPU GLSL "+external.Passes.Count+"패스",StringComparison.Ordinal),"unmodified RetroArch folder renders: "+name+" ("+external.Passes.Count+" passes)");
					Check(actual.Any(v=>v>0 && v<255),"copied RetroArch preset contains nonempty rendered picture: "+name);
					File.WriteAllBytes(Path.Combine(output,Path.GetFileNameWithoutExtension(name)+".rgba"),actual);
				}
			}
			int revision=ShaderRuntime.Revision;ShaderRuntime.Synchronize(ConfigManager.Config.Video);Check(ShaderRuntime.Revision==revision,"unchanged general video settings do not recompile shaders");
			ConfigManager.Config.Video.ShaderEnabled=false;ShaderRuntime.Synchronize(ConfigManager.Config.Video);Check(ShaderRuntime.Revision==revision+1,"general configuration reset propagates shader disable");
			ShaderRuntime.SettingsChanged-=renderer.RefreshSettings;
			Callback("OnOpenGlDeinit",gl);
			File.WriteAllBytes(Path.Combine(output,"source.rgba"),sharp);File.WriteAllBytes(Path.Combine(output,"crt.rgba"),crt);File.WriteAllBytes(Path.Combine(output,"adjusted.rgba"),changed);File.WriteAllBytes(Path.Combine(output,"afterglow.rgba"),trail);
			File.WriteAllText(Path.Combine(output,"report.json"),JsonSerializer.Serialize(new {
				tested_at_utc=DateTimeOffset.UtcNow,
				backend=es?"OpenGL ES 3":"OpenGL 3.3",renderer=gl.Renderer,version=gl.Version,
				slang_tested=args.Contains("--slang"),
				native_slang_runtime=args.Contains("--slang")?SlangShader.RuntimeVersion:null,
				native_slang_library_sha256=args.Contains("--slang")?Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"librashader.so")))).ToLowerInvariant():null,
				external_retroarch_presets=args.Contains("--external-root")?6:0,
				production_sha256=new[]{"UI/Controls/ShaderRenderer.cs","UI/Utilities/ShaderPreset.cs","UI/Utilities/ShaderImage.cs","UI/Utilities/SlangShader.cs"}.ToDictionary(p=>p,p=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(root,p)))).ToLowerInvariant()),
				checks=Checks,source_sha256=Convert.ToHexString(SHA256.HashData(sharp)),crt_sha256=Convert.ToHexString(SHA256.HashData(crt)),trail_energy=energy(trail),decay_energy=energy(decay),
				scope="Production managed renderer on Linux Mesa EGL using synthetic input. Native Slang Linux library is independently hash-pinned; Windows DLL is a separate upstream binary. These are not Windows runtime or game screenshots."
			},new JsonSerializerOptions{WriteIndented=true}));
			return 0;
		} catch(Exception ex) { Console.Error.WriteLine(ex);return 1; }
	}
}
