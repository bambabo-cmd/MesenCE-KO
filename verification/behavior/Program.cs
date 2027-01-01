using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using System.Text;
using System.Text.Json;
using System.Security.Cryptography;
using System.IO.Compression;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;

string publishDir = Path.GetFullPath(args[0]);
string nativeDir = Path.GetFullPath(args[1]);
string reportFile = Path.GetFullPath(args[2]);
Directory.CreateDirectory(Path.GetDirectoryName(reportFile)!);
string dataDir = Path.Combine(Path.GetDirectoryName(reportFile)!, "behavioral-data");
Directory.CreateDirectory(dataDir);
var results = new List<object>();
int failures = 0;
void Check(bool valid, string name) {
    results.Add(new { name, passed = valid });
    Console.WriteLine((valid ? "PASS " : "FAIL ") + name);
    if(!valid) failures++;
}
AssemblyLoadContext.Default.Resolving += (_, name) => {
    string path = Path.Combine(publishDir, name.Name + ".dll");
    return File.Exists(path) ? AssemblyLoadContext.Default.LoadFromAssemblyPath(path) : null;
};
Assembly mesen = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(publishDir, "Mesen.dll"));
string assemblySha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(publishDir, "Mesen.dll")))).ToLowerInvariant();
string? embeddedDependenciesSha256 = null;
string? embeddedWindowsCoreSha256 = null;
IntPtr ResolveNative(string name, Assembly assembly, DllImportSearchPath? path) {
    string? file = name.Contains("MesenCore") ? "MesenCore.so" : name.Contains("SkiaSharp") ? "libSkiaSharp.so" : name.Contains("HarfBuzz") ? "libHarfBuzzSharp.so" : null;
    return file is null ? IntPtr.Zero : NativeLibrary.Load(Path.Combine(nativeDir, file));
}
NativeLibrary.SetDllImportResolver(mesen, ResolveNative);
foreach(string dependency in new[] { "SkiaSharp", "HarfBuzzSharp" }) {
    NativeLibrary.SetDllImportResolver(AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(publishDir, dependency + ".dll")), ResolveNative);
}
Type TypeOf(string name) => mesen.GetType(name, true)!;
object New(string name) => Activator.CreateInstance(TypeOf(name))!;
object? Get(object obj, string name) => obj.GetType().GetProperty(name)!.GetValue(obj);
void Set(object obj, string name, object? value) => obj.GetType().GetProperty(name)!.SetValue(obj, value);
object? Call(object obj, string name, params object?[] values) => obj.GetType().GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(obj, values);
object? Static(string type, string name, params object?[] values) => TypeOf(type).GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, values);
Type cfgMgr = TypeOf("Mesen.Config.ConfigManager");
cfgMgr.GetProperty("DisableSaveSettings")!.SetValue(null, true);
cfgMgr.GetField("_homeFolder", BindingFlags.Static | BindingFlags.NonPublic)!.SetValue(null, dataDir);

try {
    string? dependenciesResource = mesen.GetManifestResourceNames().SingleOrDefault(name => name.EndsWith("Dependencies.zip", StringComparison.Ordinal));
    Check(dependenciesResource != null, "Published Mesen.dll embeds the verified native dependency archive");
    if(dependenciesResource != null) {
        using Stream dependencyStream = mesen.GetManifestResourceStream(dependenciesResource)!;
        using var dependencyBytes = new MemoryStream();
        dependencyStream.CopyTo(dependencyBytes);
        embeddedDependenciesSha256 = Convert.ToHexString(SHA256.HashData(dependencyBytes.ToArray())).ToLowerInvariant();
        Check(embeddedDependenciesSha256 == "8ed7c11111ee6db28a77be04d56e3042230af1f9c27657f636039d31ebc0064b", "Embedded dependency archive is byte-identical to official Mesen 2.2.1 Windows dependencies");
        dependencyBytes.Position = 0;
        using var dependencyZip = new ZipArchive(dependencyBytes, ZipArchiveMode.Read);
        ZipArchiveEntry coreEntry = dependencyZip.Entries.Single(entry => entry.Name == "MesenCore.dll");
        using Stream coreStream = coreEntry.Open();
        embeddedWindowsCoreSha256 = Convert.ToHexString(SHA256.HashData(coreStream)).ToLowerInvariant();
        Check(embeddedWindowsCoreSha256 == "55a5f918c8ead04d4a401fc12f0ce9e4de69bebbc484f1ca3a7c018916b1fad1", "Embedded MesenCore.dll is byte-identical to the original Windows 2.2.1 core");
    }
    object cfg = Static("Mesen.Config.Configuration", "CreateConfig")!;
    cfgMgr.GetField("_config", BindingFlags.Static | BindingFlags.NonPublic)!.SetValue(null, cfg);
    object prefs = Get(cfg, "Preferences")!;
    Check((bool)Get(prefs, "AutomaticallyCheckForUpdates")! == false, "New preferences disable update checks");
    Check((bool)Get(prefs, "AutoHideMenu")! == true, "New preferences hide menu");
    Check((bool)Get(Get(cfg, "Video")!, "UseSoftwareRenderer")! == true, "Frame callback renderer is enabled by default");
    string documents = (string)cfgMgr.GetProperty("DefaultDocumentsFolder")!.GetValue(null)!;
    Check(Path.GetFileName(documents) == "MesenCE-KO", "User profile folder is separate from upstream");
    object wizard = New("Mesen.ViewModels.SetupWizardViewModel");
    Check((bool)Get(wizard, "CheckForUpdates")! == false, "First-run wizard also defaults update checks off");
    Check((string)Get(wizard, "InstallLocation")! == documents, "Wizard points at the KO profile");

    Set(Get(cfg, "Playback")!, "SlowMotionSpeed", 37U);
    Set(Get(cfg, "Playback")!, "SlowMotionToggle", false);
    Set(Get(cfg, "Video")!, "ShaderPreset", "shaders/한글 이름/crt.glslp");
    ((System.Collections.IDictionary)Get(Get(cfg, "Video")!, "ShaderParameters")!)["MASK"] = 0.625f;
    var savedParameters = (IDictionary<string, Dictionary<string, float>>)Get(Get(cfg, "Video")!, "ShaderSavedParameters")!;
    savedParameters["shaders/preset-a.glslp"] = new() { ["MASK"] = 0.25f, ["GAMMA"] = 1.5f };
    savedParameters["shaders/preset-b.glslp"] = new() { ["MASK"] = 0.875f, ["GAMMA"] = 2.25f };
    string configFile = Path.Combine(dataDir, "roundtrip.json");
    Call(cfg, "Serialize", configFile);
    Check(File.Exists(configFile), "Production JSON source-generator writes all new config types");
    object restored = Static("Mesen.Config.Configuration", "Deserialize", configFile)!;
    Check((uint)Get(Get(restored, "Playback")!, "SlowMotionSpeed")! == 37U, "Slow-motion speed survives save and reload");
    Check((bool)Get(Get(restored, "Playback")!, "SlowMotionToggle")! == false, "Slow-motion mode survives save and reload");
    Check((string)Get(Get(restored, "Video")!, "ShaderPreset")! == "shaders/한글 이름/crt.glslp", "Unicode shader path survives save and reload");
    Check(Math.Abs((float)((System.Collections.IDictionary)Get(Get(restored, "Video")!, "ShaderParameters")!)["MASK"]! - 0.625f) < 0.0001f, "Shader parameters survive save and reload");
    var restoredSaved = (IDictionary<string, Dictionary<string, float>>)Get(Get(restored, "Video")!, "ShaderSavedParameters")!;
    Check(restoredSaved.Count == 2
        && restoredSaved["shaders/preset-a.glslp"]["MASK"] == 0.25f
        && restoredSaved["shaders/preset-a.glslp"]["GAMMA"] == 1.5f
        && restoredSaved["shaders/preset-b.glslp"]["MASK"] == 0.875f
        && restoredSaved["shaders/preset-b.glslp"]["GAMMA"] == 2.25f
        && !ReferenceEquals(restoredSaved["shaders/preset-a.glslp"], restoredSaved["shaders/preset-b.glslp"]),
        "Independent saved parameter maps for two shader presets survive save and reload");

    string omittedFile = Path.Combine(dataDir, "omitted.json");
    File.WriteAllText(omittedFile, "{\"Preferences\":{}}");
    object omitted = Static("Mesen.Config.Configuration", "Deserialize", omittedFile)!;
    Check((bool)Get(Get(omitted, "Preferences")!, "AutomaticallyCheckForUpdates")! == false, "Missing update preference stays off after deserialize");
    string explicitFile = Path.Combine(dataDir, "explicit.json");
    File.WriteAllText(explicitFile, "{\"Preferences\":{\"AutomaticallyCheckForUpdates\":true}}");
    object enabled = Static("Mesen.Config.Configuration", "Deserialize", explicitFile)!;
    Check((bool)Get(Get(enabled, "Preferences")!, "AutomaticallyCheckForUpdates")! == true, "Explicit user opt-in remains respected");

    if(args.Length > 3) {
        object portableDefaults = Static("Mesen.Config.Configuration", "Deserialize", Path.GetFullPath(args[3]))!;
        Check((int)Get(portableDefaults, "ConfigUpgrade")! == 1, "Packaged settings retain the first-run controller initialization marker");
        Check(Get(portableDefaults, "DefaultKeyMappings")!.ToString() == "Xbox, ArrowKeys", "Packaged settings request Xbox and arrow-key controller defaults");
        Check(!(bool)Get(Get(portableDefaults, "Preferences")!, "AutomaticallyCheckForUpdates")!
            && (bool)Get(Get(portableDefaults, "Preferences")!, "AutoHideMenu")!, "Packaged settings disable updates and hide the menu");
        Check((bool)Get(Get(portableDefaults, "Video")!, "UseSoftwareRenderer")!
            && !(bool)Get(Get(portableDefaults, "Video")!, "ShaderEnabled")!, "Packaged settings enable frame transport with shaders initially off");
    }

    var quoteMethod = TypeOf("Mesen.Utilities.GameShortcutHelper").GetMethod("QuoteArgument")!;
    string Quote(string value) => (string)quoteMethod.Invoke(null, new object[] { value })!;
    string[] paths = { "", "a", "two words", "한글 게임 롬.sfc", "C:\\ROMs\\game.sfc", "C:\\path with spaces\\", "\\\\server\\share name\\game.nes", "a\"b", "a\\\"b", "a\\\\\"b", "$() & `x` %VAR%", "\t\n\r" };
    bool quoteOk = paths.All(path => ParseWindowsArgs(Quote(path)).SequenceEqual(new[] { path }));
    var random = new Random(563127);
    const string alphabet = "ab 한글\\\"\t&%$()";
    for(int i = 0; i < 1000 && quoteOk; i++) {
        string value = new(Enumerable.Range(0, random.Next(0, 90)).Select(_ => alphabet[random.Next(alphabet.Length)]).ToArray());
        quoteOk &= ParseWindowsArgs(Quote(value)).SequenceEqual(new[] { value });
    }
    Check(quoteOk, "Windows shortcut quoting round-trips 1012 adversarial arguments");
    Check(ParseWindowsArgs(Quote(paths[3]) + " " + Quote(paths[5]) + " --fullscreen").SequenceEqual(new[] { paths[3], paths[5], "--fullscreen" }), "ROM, patch and fullscreen remain separate arguments");

    var association = TypeOf("Mesen.Config.FileAssociationHelper").GetMethod("UpdateWindowsFileAssociationState", BindingFlags.Static | BindingFlags.NonPublic)!;
    if(association == null) {
        Check(false, "The tested assembly includes the association ownership fix");
    } else {
    string extensionKey = @"HKEY_CURRENT_USER\Software\Classes\.sfc";
    string originalCommandKey = @"HKEY_CURRENT_USER\Software\Classes\Mesen\shell\open\command";
    string koCommandKey = @"HKEY_CURRENT_USER\Software\Classes\MesenCE.KO\shell\open\command";
    var registry = new Dictionary<string, object?> { [extensionKey] = "Mesen", [originalCommandKey] = "upstream-command" };
    var writes = new List<string>();
    Func<string, object?> read = key => registry.GetValueOrDefault(key);
    Action<string, string> write = (key, value) => { registry[key] = value; writes.Add(key); };
    void Associate(bool state) => association.Invoke(null, new object?[] { "sfc", state, @"C:\에뮬레이터 폴더\Mesen.exe", read, write });
    Associate(false);
    Check((string)registry[extensionKey]! == "Mesen" && writes.Count == 0, "KO startup leaves original Mesen association untouched");
    registry[extensionKey] = "OtherEmulator"; Associate(false);
    Check((string)registry[extensionKey]! == "OtherEmulator" && writes.Count == 0, "KO disable leaves another emulator association untouched");
    Associate(true);
    Check((string)registry[extensionKey]! == "MesenCE.KO", "Explicit association opts into the KO ProgID");
    Check(ParseWindowsArgs((string)registry[koCommandKey]!).SequenceEqual(new[] { @"C:\에뮬레이터 폴더\Mesen.exe", "%1" }), "Association command safely quotes a Unicode path with spaces");
    Check((string)registry[originalCommandKey]! == "upstream-command", "Explicit KO association preserves upstream command definition");
    Associate(false);
    Check((string)registry[extensionKey]! == "", "KO disable removes its own association");
    }

    AppBuilder.Configure(() => (Application)New("Mesen.App"))
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = true })
        .SetupWithoutStarting();

    var targetCreator = TypeOf("Mesen.Utilities.BatchBindingTargets").GetMethod("Create")!;
    var controllerEnum = TypeOf("Mesen.Config.ControllerType");
    foreach(var mappingCase in new[] {
        ("SnesController", 0, false, 12), ("SnesController", 0, true, 18),
        ("GbaController", 0, false, 10), ("GbaController", 0, true, 14),
        ("NesController", 0, false, 8), ("GameboyController", 0, false, 8),
        ("PceController", 0, false, 8), ("PceAvenuePad6", 0, false, 12),
        ("SmsController", 0, false, 7), ("SmsController", 1, false, 6),
        ("WsController", 0, false, 12), ("WsControllerVertical", 0, false, 12),
        ("Pcv2Controller", 0, false, 9)
    }) {
        object mapping = New("Mesen.Config.KeyMapping");
        object mappingModel = Activator.CreateInstance(TypeOf("Mesen.ViewModels.KeyMappingViewModel"), new object[] {
            Enum.Parse(controllerEnum, mappingCase.Item1), mapping, 0, mappingCase.Item2
        })!;
        var targets = (System.Collections.IList)targetCreator.Invoke(null, new[] { mappingModel, (object)mappingCase.Item3 })!;
        bool valid = targets.Count == mappingCase.Item4;
        for(int i = 0; i < targets.Count; i++) {
            ((Action<ushort>)Get(targets[i]!, "Write")!)((ushort)(1000 + i));
        }
        for(int i = 0; i < targets.Count; i++) {
            valid &= ((Func<ushort>)Get(targets[i]!, "Read")!)() == 1000 + i;
        }
        if(mappingCase.Item1 == "WsControllerVertical") {
            valid &= (ushort)Get(mapping, "Right")! == 1000 && (ushort)Get(mapping, "R")! == 1004;
        }
        Check(valid, $"Batch mapping {mappingCase.Item1} port {mappingCase.Item2 + 1} turbo {mappingCase.Item3}: {mappingCase.Item4} independent targets");
    }
    // Construct the production window but do not show it: OnOpened would start
    // emulation/UI threads. InputApi receives the exact-tag native Linux core.
    object window = New("Mesen.Windows.MainWindow");
    Type windowType = window.GetType();
    object model = windowType.GetField("_model", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(window)!;
    windowType.GetField("_isLinux", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(window, false);
    bool Visible() => (bool)Get(model, "IsMenuVisible")!;
    void Down(Key key, KeyModifiers mods = KeyModifiers.None) => Call(window, "OnPreviewKeyDown", null, new KeyEventArgs { Key = key, KeyModifiers = mods });
    void Up(Key key, KeyModifiers mods = KeyModifiers.None) => Call(window, "OnPreviewKeyUp", null, new KeyEventArgs { Key = key, KeyModifiers = mods });
    Check(!Visible(), "Production MainWindow starts with its menu hidden");
    for(int i = 0; i < 40; i++) Down(Key.LeftAlt, KeyModifiers.Alt);
    Check(!Visible(), "Holding Alt does not toggle on key-repeat");
    Up(Key.LeftAlt);
    Check(Visible(), "Releasing lone Alt restores menu exactly once");
    Up(Key.LeftAlt);
    Check(Visible(), "Extra Alt key-up does not toggle again");
    for(int i = 0; i < 40; i++) Down(Key.Escape);
    Check(!Visible(), "Holding Escape toggles once despite key-repeat");
    Up(Key.Escape); Down(Key.Escape); Up(Key.Escape);
    Check(Visible(), "Second Escape press restores menu");
    Down(Key.LeftAlt, KeyModifiers.Alt); Down(Key.Enter, KeyModifiers.Alt); Up(Key.Enter, KeyModifiers.Alt); Up(Key.LeftAlt);
    Check(Visible(), "Alt+Enter does not accidentally hide menu on Alt release");
    Down(Key.LeftAlt, KeyModifiers.Alt); Down(Key.LeftCtrl, KeyModifiers.Control | KeyModifiers.Alt); Up(Key.LeftCtrl, KeyModifiers.Alt); Up(Key.LeftAlt);
    Check(Visible(), "Alt used in a modifier combination does not toggle menu");
    Down(Key.LeftCtrl, KeyModifiers.Control); Down(Key.LeftAlt, KeyModifiers.Control | KeyModifiers.Alt); Up(Key.LeftCtrl, KeyModifiers.Alt); Up(Key.LeftAlt);
    Check(Visible(), "Ctrl-before-Alt combination does not toggle menu");
    Down(Key.LeftAlt, KeyModifiers.Alt); Call(window, "OnActiveChanged"); Up(Key.LeftAlt);
    Check(Visible(), "Focus changes cancel a pending Alt menu toggle");
    Down(Key.Escape); Call(window, "OnActiveChanged"); Down(Key.Escape); Up(Key.Escape);
    Check(Visible(), "Focus changes release stale Escape debounce state");
    Call(window, "ToggleMenuVisibility");
    Check(!Visible() && (bool)Get(prefs, "AutoHideMenu")!, "Menu toggle persists hidden state in actual config");
    Call(window, "ToggleMenuVisibility");
    Check(Visible() && !(bool)Get(prefs, "AutoHideMenu")!, "Menu toggle restores visibility and config together");
    // Headless does not activate an unshown window; simulate only the platform
    // focus notification while exercising the real production pointer handler.
    var activeField = typeof(WindowBase).GetField("_isActive", BindingFlags.Instance | BindingFlags.NonPublic)!;
    activeField.SetValue(window, true);
    var pointer = new Avalonia.Input.Pointer(1, PointerType.Mouse, true);
    object renderer = windowType.GetField("_rendererPanel", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(window)!;
    PointerPressedEventArgs Press(RawInputModifiers buttons, PointerUpdateKind update) {
        var ev = new PointerPressedEventArgs(renderer, pointer, (Visual)window, new Point(), 1,
            new PointerPointProperties(buttons, update), KeyModifiers.None, 1);
        Call(window, "OnRendererPointerPressed", renderer, ev);
        return ev;
    }
    PointerPressedEventArgs right = Press(RawInputModifiers.RightMouseButton, PointerUpdateKind.RightButtonPressed);
    Check(!Visible() && right.Handled, "Right-button press hides menu and is consumed");
    Press(RawInputModifiers.LeftMouseButton | RawInputModifiers.RightMouseButton, PointerUpdateKind.LeftButtonPressed);
    Check(!Visible(), "Pressing left while right is held does not trigger another right-click toggle");
    // Restore the expected initial state independently for the following cases.
    Set(model, "IsMenuVisible", false); Set(prefs, "AutoHideMenu", true);
    Press(RawInputModifiers.RightMouseButton, PointerUpdateKind.RightButtonPressed);
    Check(Visible(), "Next right-button press restores menu");
    activeField.SetValue(window, false);
    Press(RawInputModifiers.RightMouseButton, PointerUpdateKind.RightButtonPressed);
    Check(Visible(), "Inactive window does not react to right-click input");
} catch(Exception e) {
    failures++;
    Console.WriteLine("ERROR " + e);
    results.Add(new { name = "Unexpected harness exception", passed = false, detail = e.ToString() });
}
File.WriteAllText(reportFile, JsonSerializer.Serialize(new {
    testedAtUtc = DateTime.UtcNow,
    assembly = Path.Combine(publishDir, "Mesen.dll"),
    assemblySha256,
    embeddedDependenciesSha256,
    embeddedWindowsCoreSha256,
    nativeCoreSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(nativeDir, "MesenCore.so")))).ToLowerInvariant(),
    scope = "Actual compiled managed code; Avalonia headless input dispatch, exact-tag Linux native core. Not Windows/GPU runtime certification.",
    results, failures
}, new JsonSerializerOptions { WriteIndented = true }));
return failures == 0 ? 0 : 1;

static List<string> ParseWindowsArgs(string command) {
    var args = new List<string>();
    int i = 0;
    while(i < command.Length) {
        while(i < command.Length && (command[i] == ' ' || command[i] == '\t')) i++;
        if(i == command.Length) break;
        var current = new StringBuilder(); bool quoted = false;
        while(i < command.Length && (quoted || (command[i] != ' ' && command[i] != '\t'))) {
            int n = 0;
            while(i < command.Length && command[i] == '\\') { n++; i++; }
            if(i < command.Length && command[i] == '"') {
                current.Append('\\', n / 2);
                if(n % 2 != 0) current.Append('"'); else quoted = !quoted;
                i++;
            } else {
                current.Append('\\', n);
                if(i < command.Length && (quoted || (command[i] != ' ' && command[i] != '\t'))) current.Append(command[i++]);
            }
        }
        args.Add(current.ToString());
    }
    return args;
}
