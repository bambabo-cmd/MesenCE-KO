MesenCE KO R1 - managed behavior verification

The harness loads the final published Mesen.dll and invokes its actual classes.
It checks configuration defaults and JSON save/reload, the first-run portable
settings, Windows argument quoting, association ownership through an in-memory
registry adapter, independent controller binding targets, and MainWindow input
handlers using Avalonia.Headless with the exact upstream 2.2.1 Linux core.

No real Windows registry entries or desktop shortcuts are changed by the tests.
The window is constructed but not shown; the pointer tests simulate platform
focus on the unshown headless window. Rendering/GPU output and a native Windows
session are outside this harness's scope. It is not a Windows compatibility
certification, and it does not initialize OS controller drivers.

Requirements: .NET 8 SDK, Avalonia.Headless 11.3.14 from NuGet, final published
Windows x64 folder, and exact upstream Linux native dependencies for 2.2.1.

Run:
dotnet run --project BehavioralTests.csproj -c Release -- PUBLISHED_FOLDER LINUX_NATIVE_FOLDER results.json default-settings.json

The Linux native dependencies were extracted without executing the official
release binary, after checking its public SHA-256 and embedded BuildSha.txt.
Official Linux ZIP SHA-256:
c88ff4d251b407515c43d3332d641927655cd69fb538996b6a21da4509dbb58f
Upstream tag commit:
20ba206cef5ba207c21203176d02cb9f43dda9fb

results.json records the exact tested Mesen.dll hash and every assertion.

default-settings.json is a minimal first-run settings file intended to be
copied as settings.json beside Mesen.exe in the portable package. ConfigUpgrade
is deliberately 1 so the real first startup initializes platform key mappings
after its native input manager is ready. Do not replace that marker with a later
upgrade number or pre-populate all-zero native keycodes from a headless run.
