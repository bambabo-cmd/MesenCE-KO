using System.IO.Compression;
using System.Text;
using Mesen.Utilities;

// Exercise actual GLSL output with independently specified colors and history.
// No game files are needed; all fixtures are generated in the test result directory.
internal static class CompatibilityChecks
{
	private const string Vertex = "#if defined(VERTEX)\nin vec4 VertexCoord; in vec2 TexCoord; uniform mat4 MVPMatrix; out vec2 uv; void main(){gl_Position=MVPMatrix*VertexCoord;uv=TexCoord;}\n#else\nin vec2 uv; out vec4 FragColor; uniform sampler2D Texture;\n";
	private static string Fragment(string declarations, string expression) => Vertex + declarations + "\nvoid main(){FragColor=" + expression + ";}\n#endif\n";
	private static void ExpectColor(byte[] image, int red, int green, int blue, int tolerance, string label, Action<bool,string> check)
	{
		int offset=(240*640+320)*4;
		check(Math.Abs(image[offset]-red)<=tolerance && Math.Abs(image[offset+1]-green)<=tolerance && Math.Abs(image[offset+2]-blue)<=tolerance,
			label+$" (actual {image[offset]},{image[offset+1]},{image[offset+2]})");
	}

	public static void Run(string root, string output, uint[] pixels, Action submit, Func<byte[]> render, Action<string,Dictionary<string,float>?> choose, Action<bool,string> check)
	{
		string fixtures=Path.Combine(output,"compatibility");
		Directory.CreateDirectory(fixtures);
		CheckImageDecoders(fixtures,check);
		string Write(string relative, string contents) { string p=Path.Combine(fixtures,relative);Directory.CreateDirectory(Path.GetDirectoryName(p)!);File.WriteAllText(p,contents,new UTF8Encoding(false));return p; }
		void Choose(string file, Dictionary<string,float>? values=null) => choose(file,values);
		void Fill(uint color) { Array.Fill(pixels,color);submit(); }
		byte[] Picture() { byte[] picture=render();check(!ShaderRuntime.Status.Contains("실패",StringComparison.Ordinal),"compatibility pipeline applied: "+ShaderRuntime.Status);return picture; }

		string direct=Write("direct.glsl",Fragment("","vec4(texture(Texture,uv).rgb,1.0)"));
		string stages=Write("legacy-conditional.glsl","#if defined(VERTEX)\n#if __VERSION__ >= 130\n#define ATTR in\n#define VARY out\n#else\n#define ATTR attribute\n#define VARY varying\n#endif\nATTR vec4 VertexCoord;ATTR vec4 TexCoord;VARY vec2 uv;uniform mat4 MVPMatrix;void main(){gl_Position=MVPMatrix*VertexCoord;uv=TexCoord.xy;}\n#elif defined(FRAGMENT)\n#if __VERSION__ >= 130\n#define VARY in\n#define TEX texture\nout vec4 FragColor;\n#else\n#define VARY varying\n#define TEX texture2D\n#define FragColor gl_FragColor\n#endif\nVARY vec2 uv;uniform sampler2D Texture;void main(){FragColor=TEX(Texture,uv);}\n#endif\n");
		Choose(stages);Fill(0xFF4C8FD2);ExpectColor(Picture(),76,143,210,1,"conditional legacy gl_FragColor branch does not create a second active output",check);

		string? mattias=Directory.GetFiles(Path.Combine(root,"shaders"),"*.glsl",SearchOption.AllDirectories).FirstOrDefault(p=>Path.GetFileName(p).Contains("mattias",StringComparison.OrdinalIgnoreCase));
		if(mattias==null) throw new FileNotFoundException("The exact attached crt-mattias.glsl must be included in shaders for this regression test.");
		ShaderPreset mattiasPreset=ShaderPreset.Load(mattias);
		check(mattiasPreset.Parameters.Any(p=>p.Name=="CURVATURE") && mattiasPreset.Parameters.Any(p=>p.Name=="SCANSPEED"),"attached Mattias exposes curvature and crawl speed parameters");
		for(int y=0;y<240;y++)for(int x=0;x<256;x++)pixels[y*256+x]=0xFF000000u|((uint)x<<16)|((uint)(y*255/239)<<8)|(uint)(((x/16+y/16)%2)*180);
		submit();Choose(direct);byte[] mattiasBefore=Picture();
		Choose(mattias,new(){["CURVATURE"]=0,["SCANSPEED"]=0});byte[] mattiasFlat=Picture();
		Choose(mattias,new(){["CURVATURE"]=1,["SCANSPEED"]=0});byte[] mattiasCurved=Picture();
		check(!mattiasFlat.SequenceEqual(mattiasCurved),"attached Mattias curvature parameter changes actual GPU pixels");
		check(mattiasCurved.SequenceEqual(Picture()),"attached Mattias repaint uses stable FrameCount");
		File.WriteAllBytes(Path.Combine(output,"mattias-flat.rgba"),mattiasFlat);File.WriteAllBytes(Path.Combine(output,"mattias-curved.rgba"),mattiasCurved);
		OutputImages.Save(Path.Combine(output,"mattias-before.png"),mattiasBefore);
		OutputImages.Save(Path.Combine(output,"mattias-flat.png"),mattiasFlat);
		OutputImages.Save(Path.Combine(output,"mattias-curved.png"),mattiasCurved);

		Write("base/shaders/util.inc","vec3 identityColor(vec3 c){return c;}\n");
		Write("base/shaders/lut.glsl","#pragma parameter AMOUNT \"Amount\" 1.0 0.0 1.0 0.05\n#include \"util.inc\"\n" + Fragment("uniform sampler2D ColorLUT;uniform float AMOUNT;","vec4(identityColor(texture(ColorLUT,vec2(0.25,0.25)).rgb)*AMOUNT,1.0)"));
		string image=Path.Combine(fixtures,"base/images/colors.png");Directory.CreateDirectory(Path.GetDirectoryName(image)!);
		WritePng(image,2,2,new byte[]{255,0,0,255,0,255,0,255,0,0,255,255,255,255,255,255});
		Write("base/preset.glslp","shaders=1\nshader0=\"shaders/lut.glsl\"\ntextures=\"ColorLUT\"\nColorLUT=\"images/colors.png\"\nColorLUT_linear=false\nColorLUT_wrap_mode=clamp_to_edge\nAMOUNT=1.0\n");
		string inherited=Write("child/preset.glslp","#reference \"../base/preset.glslp\"\nAMOUNT=0.25\n");
		ShaderPreset resolved=ShaderPreset.Load(inherited);
		check(resolved.Values["AMOUNT"]==0.25f,"inherited unlisted parameter override is recognized");
		check(resolved.Passes[0].File==Path.Combine(fixtures,"base/shaders/lut.glsl"),"#reference shader path remains relative to declaring preset");
		check(resolved.Textures.Single().File==image,"#reference LUT path remains relative to declaring preset");
		Choose(inherited);ExpectColor(Picture(),64,0,0,2,"relative LUT and nested include render correct inherited parameter value",check);
		string inheritedSaved=Path.Combine(fixtures,"saved/inherited.glslp");Directory.CreateDirectory(Path.GetDirectoryName(inheritedSaved)!);resolved.Save(inheritedSaved,new Dictionary<string,float>(){["AMOUNT"]=0.5f});
		Choose(inheritedSaved);ExpectColor(Picture(),128,0,0,2,"saved inherited preset preserves LUT and include dependencies",check);

		Write("mipmap.glsl",Fragment("","vec4(textureLod(Texture,vec2(0.5),3.0).rgb,1.0)"));
		string mipmap=Write("mipmap.glslp","shaders=1\nshader0=\"mipmap.glsl\"\nmipmap_input0=true\nfilter_linear0=true\n");
		for(int y=0;y<240;y++)for(int x=0;x<256;x++)pixels[y*256+x]=((x+y)%2==0)?0xFF000000u:0xFFFFFFFFu;
		submit();Choose(mipmap);ExpectColor(Picture(),128,128,128,3,"mipmap_input builds usable lower levels from source image",check);
		Write("base/shaders/lut-mipmap.glsl",Fragment("uniform sampler2D ColorLUT;","vec4(textureLod(ColorLUT,vec2(0.5),1.0).rgb,1.0)"));
		string lutMipmap=Write("lut-mipmap.glslp","shaders=1\nshader0=\"base/shaders/lut-mipmap.glsl\"\ntextures=ColorLUT\nColorLUT=\"base/images/colors.png\"\nColorLUT_mipmap=true\nColorLUT_linear=true\n");
		Choose(lutMipmap);ExpectColor(Picture(),128,128,128,3,"LUT mipmaps produce expected average color",check);

		Write("quarter.glsl",Fragment("","vec4(0.25,0.25,0.25,1.0)"));
		string srgb=Write("srgb.glslp","shaders=2\nshader0=\"quarter.glsl\"\nsrgb_framebuffer0=true\nshader1=\"direct.glsl\"\n");
		Choose(srgb);ExpectColor(Picture(),64,64,64,3,"sRGB intermediate target encodes and decodes once",check);

		string history=Write("history.glsl",Fragment("uniform sampler2D PrevTexture;uniform sampler2D Prev1Texture;","vec4(texture(PrevTexture,uv).r,texture(Prev1Texture,uv).g,texture(Texture,uv).b,1.0)"));
		Choose(history);Fill(0xFF00FF00);ExpectColor(Picture(),0,0,0,1,"first history frame begins with black history",check);
		Fill(0xFFFF0000);ExpectColor(Picture(),0,0,0,1,"PrevTexture is exactly the previous submitted frame",check);
		Fill(0xFF0000FF);byte[] historyFrame=Picture();ExpectColor(historyFrame,255,255,255,1,"Prev1Texture is exactly two submitted frames old",check);
		check(historyFrame.SequenceEqual(Picture()),"Prev frame history does not advance during repaint");
		ShaderRuntime.ResetHistory();ExpectColor(Picture(),0,0,255,1,"game/state history reset clears Prev and Prev1 immediately",check);
		Fill(0xFFFFFFFF);Picture();ShaderRuntime.ResetHistory();byte[] resetRepaint=Picture();check(resetRepaint.SequenceEqual(Picture()),"repeated paused repaint after reset is deterministic");Fill(0xFF000000);
		ExpectColor(Picture(),0,0,0,1,"reset followed by repaint and fresh submit cannot reinsert old source into Prev history",check);
		Fill(0xFF0000FF);Picture();

		string scale=Write("axis-scale.glslp","shaders=1\nshader0=direct.glsl\nscale_type0=source\nscale_type_x0=absolute\nscale_x0=640\nscale_y0=2\n");
		ShaderPreset scaled=ShaderPreset.Load(scale);
		check(scaled.Passes[0].ScaleTypeX=="source" && scaled.Passes[0].ScaleTypeY=="source","shared scale type takes precedence as in RetroArch");
		string splitScale=Write("split-scale.glslp","shaders=1\nshader0=direct.glsl\nscale_type_x0=absolute\nscale_type_y0=source\nscale_x0=640\nscale_y0=2\n");
		ShaderPreset split=ShaderPreset.Load(splitScale);
		check(split.Passes[0].ScaleTypeX=="absolute" && split.Passes[0].ScaleTypeY=="source","independent axis types are preserved when no shared type is present");
		Choose(splitScale);ExpectColor(Picture(),0,0,255,1,"axis-specific scale pipeline renders correct image",check);

		string missingLut=Write("missing-lut.glslp","shaders=1\nshader0=\"base/shaders/lut.glsl\"\ntextures=ColorLUT\nColorLUT=\"missing.png\"\n");
		Choose(missingLut);byte[] retained=render();check(ShaderRuntime.Status.Contains("이전 화면 설정 유지",StringComparison.Ordinal),"missing LUT rejects candidate while retaining the previous pipeline");ExpectColor(retained,0,0,255,1,"failed LUT load leaves prior GPU output intact",check);
		Write("cycle/a.glslp","#reference \"b.glslp\"\n");string cycle=Write("cycle/b.glslp","#reference \"a.glslp\"\n");
		bool rejected=false;try{ShaderPreset.Load(cycle);}catch(InvalidDataException){rejected=true;}check(rejected,"cyclic #reference is rejected before rendering");
		Choose(direct);Fill(0xFF4C8FD2);ExpectColor(Picture(),76,143,210,1,"valid shader applies normally after multiple rejected candidates",check);
	}

	private static void CheckImageDecoders(string fixtures,Action<bool,string> check)
	{
		string png=Path.Combine(fixtures,"straight-alpha.png");WritePng(png,1,1,new byte[]{200,100,50,64});
		check(ShaderImage.Load(png,64).Rgba.SequenceEqual(new byte[]{200,100,50,64}),"PNG lookup decode preserves straight alpha and RGB channels");
		byte[] header=new byte[18];header[2]=2;header[12]=2;header[14]=2;header[16]=24;
		string plain=Path.Combine(fixtures,"bottom-origin.tga");File.WriteAllBytes(plain,header.Concat(new byte[]{255,0,0,255,255,255,0,0,255,0,255,0}).ToArray());
		check(ShaderImage.Load(plain,64).Rgba.SequenceEqual(new byte[]{255,0,0,255,0,255,0,255,0,0,255,255,255,255,255,255}),"24-bit bottom-origin TGA decodes to top-origin RGBA");
		header[2]=10;header[16]=32;header[17]=0x28;
		string packed=Path.Combine(fixtures,"packed-alpha.tga");File.WriteAllBytes(packed,header.Concat(new byte[]{0x81,0,0,255,128,0x01,0,255,0,255,255,0,0,0}).ToArray());
		check(ShaderImage.Load(packed,64).Rgba.SequenceEqual(new byte[]{255,0,0,128,255,0,0,128,0,255,0,255,0,0,255,0}),"32-bit RLE TGA preserves run length, raw packets, and alpha");
		string broken=Path.Combine(fixtures,"oversized-run.tga");File.WriteAllBytes(broken,header.Concat(new byte[]{0x84,0,0,255,255}).ToArray());
		bool rejected=false;try{ShaderImage.Load(broken,64);}catch(InvalidDataException){rejected=true;}check(rejected,"TGA RLE packet exceeding image bounds is rejected");
	}

	private static void WritePng(string path,int width,int height,byte[] pixels)
	{
		using FileStream file=File.Create(path);file.Write(new byte[]{137,80,78,71,13,10,26,10});
		void Big(uint n) { file.WriteByte((byte)(n>>24));file.WriteByte((byte)(n>>16));file.WriteByte((byte)(n>>8));file.WriteByte((byte)n); }
		void Chunk(string name,byte[] bytes) {
			byte[] type=Encoding.ASCII.GetBytes(name);Big((uint)bytes.Length);file.Write(type);file.Write(bytes);
			uint crc=0xFFFFFFFF;foreach(byte b in type.Concat(bytes)){crc^=b;for(int i=0;i<8;i++)crc=(crc&1)!=0?(crc>>1)^0xEDB88320:crc>>1;}Big(~crc);
		}
		byte[] ihdr=new byte[13];ihdr[0]=(byte)(width>>24);ihdr[1]=(byte)(width>>16);ihdr[2]=(byte)(width>>8);ihdr[3]=(byte)width;ihdr[4]=(byte)(height>>24);ihdr[5]=(byte)(height>>16);ihdr[6]=(byte)(height>>8);ihdr[7]=(byte)height;ihdr[8]=8;ihdr[9]=6;Chunk("IHDR",ihdr);
		using MemoryStream encoded=new();using(ZLibStream compressor=new(encoded,CompressionLevel.SmallestSize,true)){for(int y=0;y<height;y++){compressor.WriteByte(0);compressor.Write(pixels,y*width*4,width*4);}}
		Chunk("IDAT",encoded.ToArray());Chunk("IEND",Array.Empty<byte>());
	}
}
