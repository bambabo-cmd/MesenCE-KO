using Mesen.Utilities;

internal static class SlangChecks
{
	private const string Identity="""
#version 450
// Synthetic pipeline regression fixture, GPL-3.0-or-later.
#pragma parameter TINT "Tint" 1.0 0.0 1.0 0.1
layout(push_constant) uniform Push {
    vec4 SourceSize;
    vec4 OriginalSize;
    vec4 OutputSize;
    uint FrameCount;
    float TINT;
} params;
layout(std140, set = 0, binding = 0) uniform UBO { mat4 MVP; } global;
#pragma stage vertex
layout(location = 0) in vec4 Position;
layout(location = 1) in vec2 TexCoord;
layout(location = 0) out vec2 vTexCoord;
void main() { gl_Position = global.MVP * Position; vTexCoord = TexCoord; }
#pragma stage fragment
layout(location = 0) in vec2 vTexCoord;
layout(location = 0) out vec4 FragColor;
layout(set = 0, binding = 2) uniform sampler2D Source;
void main() { FragColor = vec4(texture(Source, vTexCoord).rgb * params.TINT, 1.0); }
""";
	public static void Run(string root,string output,uint[] pixels,Action submit,Func<byte[]> render,Action<string,Dictionary<string,float>?> choose,Action<bool,string> check,Func<byte[]> readNative,string? realMattias=null)
	{
		string folder=Path.Combine(output,"slang");Directory.CreateDirectory(folder);
		string Write(string name,string data){string path=Path.Combine(folder,name);File.WriteAllText(path,data);return path;}
		string single=Write("identity.slang",Identity);
		string preset=Write("identity.slangp","shaders=1\nshader0=identity.slang\nfilter_linear0=false\n");
		void Choose(string file,Dictionary<string,float>? values=null)=>choose(file,values);
		byte[] Picture(){byte[] picture=render();check(ShaderRuntime.Status.Contains("Slang",StringComparison.Ordinal) && !ShaderRuntime.Status.Contains("실패",StringComparison.Ordinal),"native Slang pipeline applied: "+ShaderRuntime.Status);return picture;}
		void Color(byte[] bytes,int r,int g,int b,string description){int i=(240*640+320)*4;check(Math.Abs(bytes[i]-r)<=2 && Math.Abs(bytes[i+1]-g)<=2 && Math.Abs(bytes[i+2]-b)<=2,description+$" (actual {bytes[i]},{bytes[i+1]},{bytes[i+2]})");}
		ShaderPreset metadata=ShaderPreset.Load(preset);
		check(metadata.IsSlang && metadata.Parameters.Single().Name=="TINT","native Slang metadata exposes shader parameters");
		for(int y=0;y<240;y++)for(int x=0;x<256;x++)pixels[y*256+x]=0xFF000000u|((uint)x<<16)|((uint)(y*255/239)<<8)|(uint)(((x/16+y/16)%2)*180);
		submit();Choose(preset);byte[] full=Picture();
		File.WriteAllBytes(Path.Combine(output,"slang-identity.rgba"),full);
		byte[] native=readNative();File.WriteAllBytes(Path.Combine(output,"slang-native-output.rgba"),native);
		check(native.Where((_,i)=>i%4!=3).Any(v=>v>0),"native Slang target framebuffer contains picture before presentation; TINT="+metadata.Values["TINT"]);
		check(full[1]>240 && full[(479*640)*4+1]<5,"native Slang identity keeps BGRA channels and vertical orientation (bottom "+string.Join(',',full.Take(4))+", top "+string.Join(',',full.Skip(479*640*4).Take(4))+")");
		Array.Fill(pixels,0xFF4C8FD2u);submit();Choose(preset,new(){["TINT"]=0.5f});byte[] half=Picture();Color(half,38,72,105,"native Slang parameter changes actual GPU output");
		check(half.SequenceEqual(Picture()),"native Slang repaint is deterministic");
		string saved=Path.Combine(folder,"saved.slangp");metadata.Save(saved,new Dictionary<string,float>{["TINT"]=0.25f});Choose(saved);Color(Picture(),19,36,53,"saved Slang #reference preserves source and parameter override");
		Choose(single,new(){["TINT"]=1});Color(Picture(),76,143,210,"standalone Slang source runs through generated internal preset");
		string animated=Write("animated.slang",Identity.Replace("vec4(texture(Source, vTexCoord).rgb * params.TINT, 1.0)","vec4(float(params.FrameCount % 2u), 0.0, 0.0, 1.0)",StringComparison.Ordinal));
		Choose(animated);byte[] a=Picture();check(a.SequenceEqual(Picture()),"Slang FrameCount remains stable without a new frame");submit();byte[] b=Picture();check(!a.SequenceEqual(b),"Slang FrameCount advances when the emulator submits a new frame");
		string bad=Write("invalid.slangp","shaders=1\nshader0=does-not-exist.slang\n");Choose(bad);byte[] retained=render();check(ShaderRuntime.Status.Contains("이전 화면 설정 유지",StringComparison.Ordinal) && retained.SequenceEqual(b),"invalid Slang candidate preserves previous native pipeline and output");
		string history=Write("history.slang",Identity.Replace("void main() { FragColor = vec4(texture(Source, vTexCoord).rgb * params.TINT, 1.0); }","layout(set = 0, binding = 3) uniform sampler2D OriginalHistory1;\nvoid main() { FragColor = vec4(texture(OriginalHistory1, vTexCoord).rgb,1.0); }",StringComparison.Ordinal));
		Choose(history);Array.Fill(pixels,0xFFFFFFFFu);submit();Color(Picture(),0,0,0,"native Slang first history frame starts empty");Array.Fill(pixels,0xFFFF0000u);submit();Color(Picture(),255,255,255,"native Slang OriginalHistory1 uses the previous source frame");
		ShaderRuntime.ResetHistory();byte[] reset=Picture();Color(reset,0,0,0,"native Slang history resets immediately during repaint");check(reset.SequenceEqual(Picture()),"native Slang repeated paused repaint after reset is deterministic");Array.Fill(pixels,0xFF000000u);submit();Color(Picture(),0,0,0,"native Slang reset repaint cannot seed stale history for next frame");
		Array.Fill(pixels,0xFF4C8FD2u);submit();
		if(realMattias!=null) {
			Choose(realMattias,new(){["CURVATURE"]=0,["SCANSPEED"]=0});byte[] flat=Picture();check(flat.Any(v=>v>0 && v<255),"unmodified RetroArch CRT Mattias Slang renders a nonempty picture");
			Choose(realMattias,new(){["CURVATURE"]=1,["SCANSPEED"]=0});byte[] curved=Picture();check(!flat.SequenceEqual(curved),"real CRT Mattias Slang curvature changes pixels through native runtime");File.WriteAllBytes(Path.Combine(output,"slang-mattias.rgba"),curved);
		}
		Choose(Path.Combine(root,"shaders/sharp.glslp"));byte[] glsl=render();check(ShaderRuntime.Status.Contains("GPU GLSL",StringComparison.Ordinal),"GLSL pipeline can replace Slang without restarting");Color(glsl,76,143,210,"GLSL rendering remains intact after native Slang state changes");
		File.WriteAllBytes(Path.Combine(output,"slang-identity.rgba"),full);File.WriteAllBytes(Path.Combine(output,"slang-tint.rgba"),half);
	}
}
