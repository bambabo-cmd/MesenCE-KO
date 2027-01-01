// Mesen KO Libretro GLSL preset support. GPL-3.0-or-later.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Mesen.Utilities;

public sealed class ShaderParameter
{
	public string Name { get; init; } = "";
	public string Label { get; init; } = "";
	public float Default { get; init; }
	public float Minimum { get; init; }
	public float Maximum { get; init; }
	public float Step { get; init; }
}

public sealed class ShaderLut
{
	public string Name { get; set; } = "";
	public string File { get; set; } = "";
	public bool Linear { get; set; } = true;
	public string Wrap { get; set; } = "clamp_to_border";
	public bool Mipmap { get; set; }
}

public sealed class ShaderPass
{
	public string File { get; set; } = "";
	public string Source { get; set; } = "";
	public string Alias { get; set; } = "";
	public string Wrap { get; set; } = "clamp_to_border";
	public string ScaleTypeX { get; set; } = "source";
	public string ScaleTypeY { get; set; } = "source";
	public double ScaleX { get; set; } = 1;
	public double ScaleY { get; set; } = 1;
	public bool Linear { get; set; }
	public bool FloatTarget { get; set; }
	public bool SrgbTarget { get; set; }
	public bool MipmapInput { get; set; }
	public int FrameMod { get; set; }
}

public sealed class ShaderPreset
{
	public const int MaxPasses = 64;
	public string PathName { get; private set; } = "";
	public List<ShaderPass> Passes { get; } = new();
	public List<ShaderLut> Textures { get; } = new();
	public Dictionary<string, float> Values { get; } = new(StringComparer.Ordinal);
	public List<ShaderParameter> Parameters { get; } = new();
	public int FeedbackPass { get; private set; } = -1;
	public bool IsSlang { get; private set; }
	public string RuntimePath { get; private set; } = "";
	public int PassCount => IsSlang ? _slangPassCount : Passes.Count;
	private int _slangPassCount;
	private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
	private static readonly StringComparer PathComparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
	private static readonly string[] PassKeys = { "float_framebuffer", "srgb_framebuffer", "frame_count_mod", "filter_linear", "mipmap_input", "scale_type_x", "scale_type_y", "scale_type", "scale_x", "scale_y", "texture_wrap_mode", "wrap_mode", "shader", "alias", "scale" };
	private sealed record Entry(string Value, string File, int Line);
	private Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);
	private readonly HashSet<string> _consumed = new(StringComparer.Ordinal);
	private readonly HashSet<string> _listedParameters = new(StringComparer.Ordinal);

	public static string ResolvePath(string path)
	{
		path = path.Replace('\\', Path.DirectorySeparatorChar);
		return Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(AppContext.BaseDirectory, path));
	}

	private static string RelativePath(string file, string path)
	{
		if(string.IsNullOrWhiteSpace(path) || path.IndexOfAny(new[] { '\0', '\r', '\n' }) >= 0) throw new InvalidDataException("유효하지 않은 셰이더 경로: " + file);
		return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, path.Replace('\\', Path.DirectorySeparatorChar)));
	}

	private static string ReadText(string path, int maxSize)
	{
		FileInfo file = new(path);
		if(!file.Exists || file.Length > maxSize) throw new InvalidDataException("셰이더 파일이 없거나 크기 제한을 초과했습니다: " + path);
		string text = File.ReadAllText(path, new UTF8Encoding(false, true));
		if(text.Contains('\0')) throw new InvalidDataException("셰이더에 NUL 문자가 있습니다: " + path);
		return text.TrimStart('\uFEFF');
	}

	private static string ExpandSource(string path, HashSet<string> active, int depth = 0)
	{
		path = Path.GetFullPath(path);
		if(depth >= 32 || !active.Add(path)) throw new InvalidDataException("셰이더 include가 순환하거나 32단계 제한을 초과했습니다: " + path);
		try {
			StringBuilder expanded = new();
			string[] lines = ReadText(path, 4 * 1024 * 1024).Split('\n');
			string[] visible = WithoutComments(string.Join('\n', lines)).Split('\n');
			for(int i = 0; i < lines.Length; i++) {
				Match directive = Regex.Match(visible[i], @"^\s*#\s*(include\b|pragma\s+include_optional\b)(.*)$");
				if(directive.Success) {
					Match name = Regex.Match(directive.Groups[2].Value, "^\\s*\"([^\"]+)\"\\s*$");
					if(!name.Success) throw new InvalidDataException($"따옴표로 묶은 include 경로가 필요합니다: {path}:{i + 1}");
					string include = RelativePath(path, name.Groups[1].Value);
					if(directive.Groups[1].Value.StartsWith("pragma", StringComparison.Ordinal) && !File.Exists(include)) expanded.AppendLine();
					else expanded.AppendLine(ExpandSource(include, active, depth + 1));
				} else expanded.AppendLine(lines[i]);
				if(expanded.Length > 16 * 1024 * 1024) throw new InvalidDataException("펼친 셰이더가 16 MiB 제한을 초과했습니다: " + path);
			}
			return expanded.ToString();
		} finally { active.Remove(path); }
	}

	private static double Number(string text)
	{
		if(!double.TryParse(text, NumberStyles.Float, Invariant, out double n) || !double.IsFinite(n)) throw new InvalidDataException("유효하지 않은 셰이더 숫자: " + text);
		return n;
	}
	private static bool Boolean(string value) => value.ToLowerInvariant() switch { "true" or "1" => true, "false" or "0" => false, _ => throw new InvalidDataException("유효하지 않은 셰이더 참/거짓 값: " + value) };
	private static bool Identifier(string name) => name.Length <= 128 && Regex.IsMatch(name, "^[A-Za-z_][A-Za-z0-9_]*$") && !name.StartsWith("gl_", StringComparison.Ordinal) && !name.Contains("__");
	private static bool Reserved(string name) => name is "MVPMatrix" or "FrameCount" or "FrameDirection" or "FinalViewportSize" or "Rotation" or "OriginalFPS" or "OriginalAspect" or "OriginalAspectRotated" || Regex.IsMatch(name, "^(Source|Texture|Original|Orig|Feedback|Input|Output|KoOriginal|KoOutput)(Size|Texture|InputSize|TextureSize|TexCoord)?$") || Regex.IsMatch(name, "^(Pass|PassPrev|Prev|Feedback)[0-9]*(Texture|InputSize|TextureSize|TexCoord)?$");
	private static string CheckWrap(string value) => value is "clamp_to_border" or "clamp_to_edge" or "repeat" or "mirrored_repeat" ? value : throw new InvalidDataException("지원하지 않는 wrap_mode: " + value);

	public static ShaderPreset Load(string path, IReadOnlyDictionary<string, float>? overrides = null)
	{
		ShaderPreset result = new() { PathName = ResolvePath(path) };
		result.RuntimePath = result.PathName;
		string ext = Path.GetExtension(path).ToLowerInvariant();
		if(ext is ".slang" or ".slangp") return SlangShader.LoadPreset(result.PathName, overrides);
		if(ext == ".glsl") result.Passes.Add(new() { File = result.PathName, ScaleTypeX = "viewport", ScaleTypeY = "viewport" });
		else if(ext == ".glslp") result.ParsePreset(ReadPreset(result.PathName, new(PathComparer), 0));
		else throw new InvalidDataException("GLSL(.glsl / .glslp) 또는 Slang(.slang / .slangp) 셰이더를 선택하세요. Cg(.cg / .cgp)는 지원하지 않습니다.");
		foreach(ShaderPass pass in result.Passes) {
			if(!Path.GetExtension(pass.File).Equals(".glsl", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("모든 패스는 .glsl 파일이어야 합니다: " + pass.File);
			pass.Source = ExpandSource(pass.File, new(PathComparer));
			result.ReadParameters(pass.Source);
		}
		// Simple presets need not repeat `parameters`: discover pragma names first.
		foreach(string name in result._listedParameters.Concat(result.Parameters.Select(p => p.Name)).Distinct(StringComparer.Ordinal)) {
			result._consumed.Add(name);
			if(result._entries.TryGetValue(name, out Entry? entry)) result.Values[name] = ParameterValue(entry.Value, name);
		}
		foreach(string key in result._entries.Keys) {
			if(!result._consumed.Contains(key)) throw new InvalidDataException("지원하지 않는 프리셋 옵션: " + key + " (" + result._entries[key].File + ":" + result._entries[key].Line + ")");
		}
		foreach(ShaderParameter p in result.Parameters) {
			float value = result.Values.TryGetValue(p.Name, out float v) ? v : p.Default;
			if(overrides != null && overrides.TryGetValue(p.Name, out float changed) && float.IsFinite(changed)) value = changed;
			result.Values[p.Name] = Math.Clamp(value, p.Minimum, p.Maximum);
		}
		return result;
	}

	public static ShaderPreset CreateSlang(string originalPath, string runtimePath, IEnumerable<ShaderParameter> parameters, Dictionary<string, float> values, int passCount = 0)
	{
		ShaderPreset result = new() { PathName = ResolvePath(originalPath), RuntimePath = ResolvePath(runtimePath), IsSlang = true, _slangPassCount = passCount };
		result.Parameters.AddRange(parameters);
		foreach(var pair in values) result.Values[pair.Key] = pair.Value;
		return result;
	}

	private static float ParameterValue(string text, string name)
	{
		double n = Number(text);
		if(Math.Abs(n) > 1e20) throw new InvalidDataException("매개변수 값 범위 오류: " + name);
		return (float)n;
	}

	private static Dictionary<string, Entry> ReadPreset(string path, HashSet<string> active, int depth)
	{
		path = Path.GetFullPath(path);
		if(depth >= 32 || !active.Add(path)) throw new InvalidDataException("프리셋 참조가 순환하거나 32단계 제한을 초과했습니다: " + path);
		try {
			Dictionary<string, Entry> inherited = new(StringComparer.Ordinal), local = new(StringComparer.Ordinal);
			string[] lines = ReadText(path, 1024 * 1024).Split('\n');
			for(int i = 0; i < lines.Length; i++) {
				string line = lines[i].Trim();
				if(line.Length == 0) continue;
				Match reference = Regex.Match(line, @"^#\s*(reference|include)\b(.*)$");
				if(reference.Success) {
					string target = ReadValue(reference.Groups[2].Value, path, i + 1);
					string parent = RelativePath(path, target);
					if(!Path.GetExtension(parent).Equals(".glslp", StringComparison.OrdinalIgnoreCase) && reference.Groups[1].Value == "reference") throw new InvalidDataException("#reference는 GLSL 프리셋(.glslp)을 가리켜야 합니다: " + parent);
					foreach(var entry in ReadPreset(parent, active, depth + 1)) inherited[entry.Key] = entry.Value;
					continue;
				}
				if(line.StartsWith('#') || line.StartsWith("//", StringComparison.Ordinal)) continue;
				Match assignment = Regex.Match(line, @"^([A-Za-z_][A-Za-z0-9_]*)\s*=\s*(.*)$");
				if(!assignment.Success) throw new InvalidDataException($"프리셋 구문 오류: {path}:{i + 1}: {line}");
				string key = assignment.Groups[1].Value;
				if(key == "imports" || key.StartsWith("import_", StringComparison.Ordinal)) throw new InvalidDataException("에뮬레이터 메모리 import를 사용하는 프리셋은 지원하지 않습니다: " + key);
				local[key] = new(ReadValue(assignment.Groups[2].Value, path, i + 1), path, i + 1);
			}
			// Each value retains its declaring file, so inherited paths remain relative
			// to their original preset instead of accidentally following the child.
			foreach(var entry in local) inherited[entry.Key] = entry.Value;
			return inherited;
		} finally { active.Remove(path); }
	}

	private static string ReadValue(string text, string path, int line)
	{
		text = text.Trim();
		if(text.StartsWith('"')) {
			int end = text.IndexOf('"', 1);
			if(end < 0) throw new InvalidDataException($"닫는 따옴표가 없습니다: {path}:{line}");
			string tail = text[(end + 1)..].Trim();
			if(tail.Length > 0 && !tail.StartsWith('#') && !tail.StartsWith("//", StringComparison.Ordinal)) throw new InvalidDataException($"따옴표 뒤 프리셋 구문 오류: {path}:{line}");
			return text[1..end];
		}
		int comment = text.IndexOf('#');
		if(comment >= 0) text = text[..comment].TrimEnd();
		if(text.Contains('"') || text.Length == 0) throw new InvalidDataException($"유효하지 않은 프리셋 값: {path}:{line}");
		return text;
	}

	private void ParsePreset(Dictionary<string, Entry> entries)
	{
		_entries = entries;
		string Get(string key, string fallback = "") => entries.TryGetValue(key, out Entry? v) ? v.Value : fallback;
		double countValue = Number(Get("shaders", "0"));
		if(countValue < 1 || countValue > MaxPasses || countValue != Math.Truncate(countValue)) throw new InvalidDataException($"GLSL 프리셋은 1~{MaxPasses}패스를 지원합니다.");
		int count = (int)countValue;
		_consumed.UnionWith(new[] { "shaders", "parameters", "textures", "feedback_pass" });
		// Invalid pass indices are format errors, even if an input file is missing.
		foreach(string key in entries.Keys) {
			foreach(string prefix in PassKeys) {
				if(key.StartsWith(prefix, StringComparison.Ordinal) && int.TryParse(key[prefix.Length..], out int index) && index >= count) throw new InvalidDataException("패스 번호 범위 오류: " + key);
			}
		}
		if(entries.ContainsKey("feedback_pass")) {
			double feedback = Number(Get("feedback_pass"));
			if(feedback < -1 || feedback >= count || feedback != Math.Truncate(feedback)) throw new InvalidDataException("feedback_pass 범위 오류.");
			FeedbackPass = (int)feedback;
		}
		HashSet<string> aliases = new(StringComparer.Ordinal);
		for(int i = 0; i < count; i++) {
			foreach(string key in PassKeys) _consumed.Add(key + i);
			if(!entries.TryGetValue("shader" + i, out Entry? shader) || shader.Value.Length == 0) throw new InvalidDataException("shader" + i + "가 없습니다.");
			bool hasScale = new[] { "scale", "scale_x", "scale_y", "scale_type", "scale_type_x", "scale_type_y" }.Any(k => entries.ContainsKey(k + i));
			string scaleType = i == count - 1 && !hasScale ? "viewport" : "source";
			ShaderPass p = new() {
				File = RelativePath(shader.File, shader.Value),
				Alias = Get("alias" + i), Wrap = CheckWrap(Get("wrap_mode" + i, Get("texture_wrap_mode" + i, "clamp_to_border"))),
				ScaleTypeX = Get("scale_type" + i, Get("scale_type_x" + i, scaleType)),
				ScaleTypeY = Get("scale_type" + i, Get("scale_type_y" + i, scaleType)),
				ScaleX = Number(Get("scale" + i, Get("scale_x" + i, "1"))),
				ScaleY = Number(Get("scale" + i, Get("scale_y" + i, "1"))),
				Linear = Boolean(Get("filter_linear" + i, "false")), FloatTarget = Boolean(Get("float_framebuffer" + i, "false")),
				SrgbTarget = Boolean(Get("srgb_framebuffer" + i, "false")), MipmapInput = Boolean(Get("mipmap_input" + i, "false"))
			};
			if(p.Alias.Length > 0 && (!Identifier(p.Alias) || Reserved(p.Alias) || aliases.Any(a => Symbols(a).Intersect(Symbols(p.Alias), StringComparer.Ordinal).Any()) || !aliases.Add(p.Alias))) throw new InvalidDataException("유효하지 않거나 중복된 패스 별칭: " + p.Alias);
			CheckScale(p.ScaleTypeX, p.ScaleX); CheckScale(p.ScaleTypeY, p.ScaleY);
			if(entries.ContainsKey("frame_count_mod" + i)) {
				double mod = Number(Get("frame_count_mod" + i));
				if(mod < 0 || mod > int.MaxValue || mod != Math.Truncate(mod)) throw new InvalidDataException("frame_count_mod 범위 오류.");
				p.FrameMod = (int)mod;
			}
			Passes.Add(p);
		}
		foreach(string name in Names(Get("textures"))) {
			if(!Identifier(name) || Reserved(name) || aliases.Any(a => Symbols(a).Intersect(Symbols(name), StringComparer.Ordinal).Any()) || Textures.Any(t => Symbols(t.Name).Intersect(Symbols(name), StringComparer.Ordinal).Any()) || _consumed.Contains(name)) throw new InvalidDataException("유효하지 않거나 충돌하는 LUT 이름: " + name);
			_consumed.UnionWith(new[] { name, name + "_linear", name + "_wrap_mode", name + "_mipmap" });
			if(!entries.TryGetValue(name, out Entry? texture) || texture.Value.Length == 0) throw new InvalidDataException("LUT 파일 경로가 없습니다: " + name);
			ShaderLut lut = new() { Name = name, File = RelativePath(texture.File, texture.Value), Linear = Boolean(Get(name + "_linear", "true")), Wrap = CheckWrap(Get(name + "_wrap_mode", "clamp_to_border")), Mipmap = Boolean(Get(name + "_mipmap", "false")) };
			if(!File.Exists(lut.File)) throw new InvalidDataException("LUT 텍스처 파일이 없습니다: " + lut.File);
			Textures.Add(lut);
		}
		foreach(string name in Names(Get("parameters"))) {
			if(!Identifier(name) || Reserved(name) || _consumed.Contains(name) || aliases.Any(a => Symbols(a).Contains(name, StringComparer.Ordinal))) throw new InvalidDataException("유효하지 않거나 충돌하는 매개변수 이름: " + name);
			_listedParameters.Add(name);
		}
	}

	private static IEnumerable<string> Names(string text) => text.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.Ordinal);
	private static IEnumerable<string> Symbols(string name) => new[] { name, name + "Texture", name + "InputSize", name + "TextureSize", name + "TexCoord" };
	private static void CheckScale(string type, double value)
	{
		if(type is not ("source" or "viewport" or "absolute" or "original")) throw new InvalidDataException("지원하지 않는 scale_type: " + type);
		if(value <= 0 || value > 16384 || type == "absolute" && value != Math.Truncate(value)) throw new InvalidDataException("셰이더 배율 또는 절대 크기 범위 오류.");
	}

	private void ReadParameters(string source)
	{
		foreach(string line in WithoutComments(source).Split('\n')) {
			if(!Regex.IsMatch(line, @"^\s*#\s*pragma\s+parameter\b")) continue;
			Match m = Regex.Match(line, "^\\s*#\\s*pragma\\s+parameter\\s+([A-Za-z_][A-Za-z0-9_]*)\\s+\"([^\"]*)\"\\s+([-+0-9.eE]+)\\s+([-+0-9.eE]+)\\s+([-+0-9.eE]+)(?:\\s+([-+0-9.eE]+))?\\s*$");
			if(!m.Success) throw new InvalidDataException("유효하지 않은 #pragma parameter: " + line.Trim());
			string name = m.Groups[1].Value;
			if(!Identifier(name) || Reserved(name) || Textures.Any(t => Symbols(t.Name).Contains(name, StringComparer.Ordinal)) || Passes.Any(p => p.Alias.Length > 0 && Symbols(p.Alias).Contains(name, StringComparer.Ordinal))) throw new InvalidDataException("유효하지 않거나 충돌하는 매개변수 이름: " + name);
			if(Parameters.Any(p => p.Name == name)) continue;
			float min = (float)Number(m.Groups[4].Value), max = (float)Number(m.Groups[5].Value);
			if(min > max || !float.IsFinite(min) || !float.IsFinite(max)) throw new InvalidDataException("매개변수 범위 오류: " + name);
			float def = (float)Number(m.Groups[3].Value);
			float step = m.Groups[6].Success ? (float)Number(m.Groups[6].Value) : (max - min) / 10;
			if(!float.IsFinite(def) || !float.IsFinite(step) || step < 0) throw new InvalidDataException("매개변수 숫자 오류: " + name);
			Parameters.Add(new() { Name = name, Label = m.Groups[2].Value, Default = Math.Clamp(def, min, max), Minimum = min, Maximum = max, Step = step > 0 ? step : 1 });
		}
	}

	public void Save(string path, IReadOnlyDictionary<string, float> values)
	{
		if(IsSlang) { SlangShader.SavePreset(this, path, values); return; }
		path = Path.GetFullPath(path);
		StringBuilder b = new("# Mesen KO GLSL preset. Shader authors retain their original licenses.\n");
		void Put(string key, string value) { if(value.IndexOfAny(new[] { '"', '\n', '\r', '\0' }) >= 0) throw new InvalidDataException("프리셋 값에 따옴표 또는 줄바꿈을 사용할 수 없습니다."); b.Append(key).Append(" = \"").Append(value).AppendLine("\""); }
		Put("shaders", Passes.Count.ToString(Invariant));
		for(int i = 0; i < Passes.Count; i++) {
			ShaderPass p = Passes[i];
			Put("shader" + i, Path.GetRelativePath(Path.GetDirectoryName(path)!, p.File).Replace('\\', '/'));
			if(p.Alias.Length > 0) Put("alias" + i, p.Alias);
			Put("filter_linear" + i, p.Linear ? "true" : "false"); Put("float_framebuffer" + i, p.FloatTarget ? "true" : "false"); Put("wrap_mode" + i, p.Wrap);
			Put("srgb_framebuffer" + i, p.SrgbTarget ? "true" : "false"); Put("mipmap_input" + i, p.MipmapInput ? "true" : "false");
			Put("scale_type_x" + i, p.ScaleTypeX); Put("scale_type_y" + i, p.ScaleTypeY);
			Put("scale_x" + i, p.ScaleX.ToString("R", Invariant)); Put("scale_y" + i, p.ScaleY.ToString("R", Invariant));
			if(p.FrameMod > 0) Put("frame_count_mod" + i, p.FrameMod.ToString(Invariant));
		}
		if(FeedbackPass >= 0) Put("feedback_pass", FeedbackPass.ToString(Invariant));
		if(Textures.Count > 0) {
			Put("textures", string.Join(';', Textures.Select(t => t.Name)));
			foreach(ShaderLut t in Textures) {
				Put(t.Name, Path.GetRelativePath(Path.GetDirectoryName(path)!, t.File).Replace('\\', '/'));
				Put(t.Name + "_linear", t.Linear ? "true" : "false"); Put(t.Name + "_wrap_mode", t.Wrap); Put(t.Name + "_mipmap", t.Mipmap ? "true" : "false");
			}
		}
		Put("parameters", string.Join(';', Parameters.Select(p => p.Name).Concat(_listedParameters).Distinct(StringComparer.Ordinal)));
		foreach(ShaderParameter p in Parameters) Put(p.Name, Math.Clamp(values.TryGetValue(p.Name, out float v) && float.IsFinite(v) ? v : Values.GetValueOrDefault(p.Name, p.Default), p.Minimum, p.Maximum).ToString("R", Invariant));
		foreach(string name in _listedParameters.Where(n => Parameters.All(p => p.Name != n))) {
			if(Values.TryGetValue(name, out float value)) Put(name, (values.TryGetValue(name, out float v) && float.IsFinite(v) ? v : value).ToString("R", Invariant));
		}
		File.WriteAllText(path, b.ToString(), new UTF8Encoding(false));
	}

	public static string StageSource(string source, bool vertex, bool es)
	{
		StringBuilder body = new();
		int version = es ? 300 : 330;
		string[] original = source.Split('\n'), visible = WithoutComments(source).Split('\n');
		for(int i = 0; i < original.Length; i++) {
			Match v = Regex.Match(visible[i], @"^\s*#\s*version\s+(\d+)(?:\s+(es|core|compatibility))?\s*$");
			if(v.Success) {
				int requested = int.Parse(v.Groups[1].Value, Invariant);
				if(es && v.Groups[2].Value == "es") version = Math.Max(version, requested);
				else if(!es && v.Groups[2].Value != "es") version = Math.Max(version, requested);
				body.AppendLine();
			} else if(Regex.IsMatch(visible[i], @"^\s*#\s*pragma\s+parameter\b")) body.AppendLine();
			else body.AppendLine(original[i]);
		}
		string text = body.ToString();
		string stage = (vertex ? "#define VERTEX 1\n" : "#define FRAGMENT 1\n") + "#define PARAMETER_UNIFORM 1\n";
		StringBuilder prefix = new($"#version {version}{(es ? " es" : "")}\n");
		if(es) prefix.AppendLine("precision highp float;\nprecision highp int;");
		prefix.Append(stage);
		if(!vertex) prefix.Append(LegacyOutputProbe(text, stage));
		Dictionary<string, string> replacements = new(StringComparer.Ordinal) {
			["attribute"] = "in", ["varying"] = vertex ? "out" : "in", ["texture2D"] = "texture", ["texture2DProj"] = "textureProj",
			["texture2DLod"] = "textureLod", ["texture2DLodEXT"] = "textureLod", ["texture2DGradEXT"] = "textureGrad", ["textureCube"] = "texture",
			["textureCubeLod"] = "textureLod", ["textureCubeLodEXT"] = "textureLod"
		};
		if(!vertex) replacements["gl_FragColor"] = "KoLegacyFragColor";
		return prefix.AppendLine("#line 1").Append(RewriteTokens(text, replacements)).ToString();
	}

	private static string LegacyOutputProbe(string source, string stage)
	{
		// A directive-only probe uses the real GLSL preprocessor, including macros
		// and nested conditionals. Inactive legacy branches must not create another
		// fragment output (crt-mattias and other COMPAT-style shaders).
		StringBuilder probe = new();
		HashSet<string> macros = new(StringComparer.Ordinal);
		string[] lines = WithoutComments(source).Split('\n');
		for(int i = 0; i < lines.Length; i++) {
			string line = lines[i];
			while(line.TrimEnd().EndsWith('\\') && i + 1 < lines.Length) line = line.TrimEnd()[..^1] + lines[++i];
			Match directive = Regex.Match(line, @"^\s*#\s*([A-Za-z_][A-Za-z0-9_]*)(.*)$");
			if(directive.Success) {
				string op = directive.Groups[1].Value;
				if(op is "define" or "undef") {
					Match name = Regex.Match(directive.Groups[2].Value, @"^\s*([A-Za-z_][A-Za-z0-9_]*)");
					if(name.Success) macros.Add(name.Groups[1].Value);
				}
				if(op is "if" or "ifdef" or "ifndef" or "elif" or "else" or "endif" or "define" or "undef") probe.AppendLine(line);
			}
			if(Regex.IsMatch(line, @"\bgl_FragColor\b") && (!directive.Success || directive.Groups[1].Value == "define")) probe.AppendLine("#define KoNeedsLegacyFragColor 1");
		}
		probe.AppendLine("#ifdef KoNeedsLegacyFragColor\nout vec4 KoLegacyFragColor;\n#endif\n#undef KoNeedsLegacyFragColor");
		foreach(string macro in macros) probe.Append("#undef ").AppendLine(macro);
		probe.AppendLine("#undef VERTEX\n#undef FRAGMENT\n#undef PARAMETER_UNIFORM");
		probe.Append(stage);
		return probe.ToString();
	}

	private static string WithoutComments(string source) => ScanTokens(source, null, true);
	private static string RewriteTokens(string source, IReadOnlyDictionary<string, string> replacements) => ScanTokens(source, replacements, false);
	private static string ScanTokens(string source, IReadOnlyDictionary<string, string>? replacements, bool maskComments)
	{
		StringBuilder result = new(source.Length);
		for(int i = 0; i < source.Length;) {
			int start = i;
			bool comment = i + 1 < source.Length && source[i] == '/' && source[i + 1] is '/' or '*';
			if(comment) {
				bool block = source[i + 1] == '*'; i += 2;
				if(block) { while(i + 1 < source.Length && !(source[i] == '*' && source[i + 1] == '/')) i++; i = Math.Min(source.Length, i + 2); }
				else while(i < source.Length && source[i] != '\n') i++;
				for(int n = start; n < i; n++) result.Append(maskComments && source[n] != '\n' && source[n] != '\r' ? ' ' : source[n]);
			} else if(source[i] is '"' or '\'') {
				char quote = source[i++];
				while(i < source.Length) { if(source[i] == '\\' && i + 1 < source.Length) i += 2; else if(source[i++] == quote) break; }
				result.Append(source, start, i - start);
			} else if(char.IsAsciiLetter(source[i]) || source[i] == '_') {
				i++; while(i < source.Length && (char.IsAsciiLetterOrDigit(source[i]) || source[i] == '_')) i++;
				string token = source[start..i];
				result.Append(replacements != null && replacements.TryGetValue(token, out string? replacement) ? replacement : token);
			} else result.Append(source[i++]);
		}
		return result.ToString();
	}
}
