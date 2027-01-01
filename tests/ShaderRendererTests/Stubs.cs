using System;
using System.Collections.Generic;
namespace Mesen.Config {
	public class VideoConfig { public bool ShaderEnabled {get;set;}=true;public string ShaderPreset {get;set;}="";public Dictionary<string,float> ShaderParameters {get;set;}=new(); }
	public class TestConfig { public VideoConfig Video {get;}=new(); }
	public static class ConfigManager { public static TestConfig Config {get;}=new();public static string HomeFolder=>AppContext.BaseDirectory; }
}
namespace Mesen.Interop { public struct SoftwareRendererSurface { public IntPtr FrameBuffer;public uint Width,Height;public bool IsDirty; } }
