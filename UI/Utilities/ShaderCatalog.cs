using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Mesen.Utilities;

public sealed record ShaderCatalogEntry(string Label, string Path, bool IsPreset, int BuiltInOrder = int.MaxValue)
{
	public override string ToString() => Label;
}

public sealed record ShaderCatalogResult(IReadOnlyList<ShaderCatalogEntry> Entries, int SkippedEntries);

/// <summary>Discovers copied shader files without parsing or rewriting the user's shader tree.</summary>
public static class ShaderCatalog
{
	public static StringComparer PathComparer => OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
	private static readonly (string Path, string Label)[] BuiltIns = {
		("sharp.glslp", "선명한 기본 화면"),
		("smooth.glslp", "부드러운 화면"),
		("scanlines.glslp", "주사선"),
		("crt.glslp", "가벼운 CRT"),
		("mesen-crt-pi.glslp", "CRT-Pi"),
		("crt-mattias.glslp", "CRT Mattias"),
		("real-crt-phosphor/real-crt-phosphor.glslp", "Real CRT Phosphor 1.4.3 · 기본"),
		("real-crt-phosphor/real-crt-phosphor-up2x.glslp", "Real CRT Phosphor · 2배 입력"),
		("real-crt-phosphor/real-crt-phosphor-up3x.glslp", "Real CRT Phosphor · 3배 입력"),
		("real-crt-phosphor/real-crt-phosphor-up4x.glslp", "Real CRT Phosphor · 4배 입력")
	};

	public static ShaderCatalogResult Discover(string directory)
	{
		directory = Path.GetFullPath(directory);
		List<ShaderCatalogEntry> entries = new();
		if(!Directory.Exists(directory)) return new(entries, 0);
		Stack<string> pending = new();
		HashSet<string> visited = new(PathComparer);
		pending.Push(directory);
		int skipped = 0;
		while(pending.TryPop(out string? current)) {
			if(!visited.Add(current)) continue;
			try {
				foreach(string path in Directory.EnumerateFileSystemEntries(current)) {
					try {
						FileAttributes attributes = File.GetAttributes(path);
						if((attributes & FileAttributes.Directory) != 0) {
							// Do not recurse through junctions/symlinks into the same or an unrelated tree.
							if((attributes & FileAttributes.ReparsePoint) == 0) pending.Push(path);
							continue;
						}
						string extension = Path.GetExtension(path);
						bool preset = extension.Equals(".glslp", StringComparison.OrdinalIgnoreCase) || extension.Equals(".slangp", StringComparison.OrdinalIgnoreCase);
						bool slang = extension.Equals(".slang", StringComparison.OrdinalIgnoreCase);
						if(!preset && !slang && !extension.Equals(".glsl", StringComparison.OrdinalIgnoreCase)) continue;
						string relative = Path.GetRelativePath(directory, path).Replace('\\', '/');
						int builtIn = Array.FindIndex(BuiltIns, p => PathComparer.Equals(p.Path, relative));
						string label = builtIn >= 0 ? BuiltIns[builtIn].Label : (preset ? "프리셋 · " : slang ? "Slang · " : "GLSL · ") + relative;
						entries.Add(new(label, path, preset, builtIn >= 0 ? builtIn : int.MaxValue));
					} catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) { skipped++; }
				}
			} catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) { skipped++; }
		}
		return new(entries.OrderBy(p => p.BuiltInOrder).ThenByDescending(p => p.IsPreset).ThenBy(p => p.Label, StringComparer.OrdinalIgnoreCase).ToList(), skipped);
	}
}
