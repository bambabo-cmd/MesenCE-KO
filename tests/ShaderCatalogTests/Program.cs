using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using Mesen.Utilities;

string sourceRoot = Path.GetFullPath(args.Length > 0 ? args[0] : ".");
string productionFile = Path.Combine(sourceRoot, "UI", "Utilities", "ShaderCatalog.cs");
if(!File.Exists(productionFile)) {
    Console.Error.WriteLine("Pass the MesenCE source root as the first argument.");
    return 2;
}

string fixture = Path.Combine(Path.GetTempPath(), "mesen-shader-catalog-" + Guid.NewGuid().ToString("N"));
List<CheckResult> checks = new();
List<string> discovered = new();
string? linkSkip = null;
int shippedCount = 0;
void Check(string name, bool passed, string detail) => checks.Add(new(name, passed ? "pass" : "fail", detail));

try {
    Directory.CreateDirectory(Path.Combine(fixture, "폴더 이름", "sub"));
    Directory.CreateDirectory(Path.Combine(fixture, "폴더 이름", "slang"));
    string[] files = {
        "crt.glslp", "폴더 이름/same.glslp", "폴더 이름/sub/same.GLSLP",
        "폴더 이름/sub/effect.GLSL", "폴더 이름/slang/chain.SLANGP",
        "폴더 이름/slang/effect.SLANG", "폴더 이름/ignored.cgp", "폴더 이름/ignored.cg"
    };
    foreach(string file in files) File.WriteAllText(Path.Combine(fixture, file), "");
    try {
        Directory.CreateSymbolicLink(Path.Combine(fixture, "폴더 이름", "loop"), fixture);
    } catch(Exception ex) when(ex is UnauthorizedAccessException or IOException or PlatformNotSupportedException) {
        linkSkip = ex.GetType().Name + ": " + ex.Message;
    }

    ShaderCatalogResult result = ShaderCatalog.Discover(fixture);
    discovered = result.Entries.Select(e => Path.GetRelativePath(fixture, e.Path).Replace('\\', '/')).ToList();
    Check("recursive_discovery", result.Entries.Count == 6,
        "Both nested folders and all six supported preset/source fixtures must be discovered.");
    Check("unicode_and_spaces", discovered.Count(p => p.StartsWith("폴더 이름/", StringComparison.Ordinal)) == 5,
        "Korean names and spaces must survive filesystem discovery.");
    Check("duplicate_basename_labels", result.Entries.Select(e => e.Label).Distinct().Count() == 6,
        "The two same.glslp basenames must retain distinct relative-path labels.");
    Check("supported_extensions_ignore_case", new[] { ".glsl", ".glslp", ".slang", ".slangp" }
        .All(extension => result.Entries.Any(e => Path.GetExtension(e.Path).Equals(extension, StringComparison.OrdinalIgnoreCase))),
        "GLSL, GLSLP, Slang and SLANGP are discovered, including uppercase extensions.");
    Check("presets_before_sources", result.Entries.Take(4).All(e => e.IsPreset) && result.Entries.Skip(4).All(e => !e.IsPreset),
        "All four presets precede both standalone source files.");
    Check("builtin_label_and_order", result.Entries.Count > 0 && result.Entries[0].Label == "가벼운 CRT",
        "The root crt.glslp retains its friendly built-in label and priority.");
    Check("unsupported_cg_filtered", !discovered.Any(p => p.EndsWith(".cg", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".cgp", StringComparison.OrdinalIgnoreCase)),
        "Legacy Cg source and presets are not offered as supported entries.");
    checks.Add(linkSkip == null
        ? new("symlink_cycle", result.Entries.Count == 6 ? "pass" : "fail", "A symbolic link to the root does not recurse or duplicate entries.")
        : new("symlink_cycle", "skip", linkSkip));
    Check("missing_folder", ShaderCatalog.Discover(Path.Combine(fixture, "absent")).Entries.Count == 0,
        "A folder that does not exist produces an empty catalog.");
    shippedCount = ShaderCatalog.Discover(Path.Combine(sourceRoot, "shaders")).Entries.Count;
} catch(Exception ex) {
    checks.Add(new("execution", "fail", ex.ToString()));
} finally {
    if(Directory.Exists(fixture)) Directory.Delete(fixture, true);
}

bool passed = checks.All(c => c.Status != "fail");
string reportPath = Path.Combine(sourceRoot, "tests", "ShaderCatalogTests", "results", "report.json");
Directory.CreateDirectory(Path.GetDirectoryName(reportPath)!);
var report = new {
    schema_version = 1,
    passed,
    recorded_utc = DateTimeOffset.UtcNow,
    runtime = RuntimeInformation.FrameworkDescription,
    operating_system = RuntimeInformation.OSDescription,
    production_source = "UI/Utilities/ShaderCatalog.cs",
    production_source_sha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(productionFile))).ToLowerInvariant(),
    fixture_entries = discovered,
    shipped_catalog_entries = shippedCount,
    checks
};
File.WriteAllText(reportPath, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }) + Environment.NewLine);
foreach(CheckResult check in checks) Console.WriteLine($"{check.Status.ToUpperInvariant()}: {check.Name}");
Console.WriteLine($"Shipped catalog entries: {shippedCount}");
Console.WriteLine($"Report: {reportPath}");
return passed ? 0 : 1;

internal sealed record CheckResult(string Name, string Status, string Detail);
