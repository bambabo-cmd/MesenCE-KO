# Third-party notices for Mesen KO Windows x64

This inventory follows the runtime/native dependency graph of the published Windows x64 build. Build-only packages are omitted. Package names, versions, license declarations, copyright statements, and repository URLs come from the original NuGet metadata; those metadata files are preserved beside the notices.

## License boundaries

- MesenCE 2.2.1 and this modified emulator source: GNU GPL version 3 or later, as stated in the original upstream README. The complete upstream license and original About acknowledgments are in `mesen-upstream/`. The full corresponding modified source is supplied separately.
- Bundled .NET runtime and application libraries retain their own licenses. Original bundled license/notice files have been copied without modification. Where a NuGet archive contains only a license expression, the original metadata is preserved and an upstream source license is included when available.
- Shader files are optional, separately loaded data under `../shaders/`; they are not relabeled by the emulator license. Gens KO sample shaders use GPL-2.0; CRT-Pi uses its original GPL-2.0-or-later notice. See `../shaders/LICENSE.txt` and `../shaders/GPL-2.0.txt`.
- Real CRT Phosphor 1.4.3 by gunkun (건군) has separate custom non-commercial terms. Keep `../shaders/real-crt-phosphor/LICENSE.txt` and `LICENSE_KR.txt` with those files. Those files are not licensed under the Mesen GPL notice.

## R2 shader runtime additions

The R2 package adds the upstream librashader 0.12 Windows x64 OpenGL runtime and
its app-local Microsoft runtime dependencies. Exact file hashes, architecture,
required OpenGL API exports, and import closure are checked by
`../build-support/verify_librashader.py` in the corresponding source package.

| Component | Version / source | Original notices |
| --- | --- | --- |
| librashader implementation and C API header | 0.12.0, commit `87e8a97b50516d997defeaa168173dcd185d4022` | [Source and licenses](librashader/RUNTIME_SOURCES_KO.txt), including MPL 2.0 and the separately licensed C API header |
| librashader transitive dependencies | Exact dependency versions from the official release lockfile | [Dependency notices](librashader/dependencies/) |
| Microsoft Visual C++ runtime | 14.44.35211.0 | [Original licenses and provenance](Microsoft_Visual_Cpp_Runtime/) |
| Microsoft legacy D3DX runtime | Microsoft.DXSDK.D3DX 9.29.952.8 | [Original license and notices](Microsoft_DXSDK_D3DX/) |
| Microsoft DirectX Shader Compiler | Microsoft.Direct3D.DXC 1.9.2609.5 | [Original license and notices](Microsoft_DirectX_Shader_Compiler/) |

The attached CRT Mattias source is preserved byte for byte, with its author and
source URL. It is not relabeled as GPL; see
`../shaders/CRT_MATTIAS_NOTICE.txt` for the attachment provenance and hash.

The Linux librashader used for regression tests is a separate, pinned Mesen-fork
build; its provenance is recorded in `librashader/RUNTIME_SOURCES_KO.txt`.
Linux rendering results are not a claim of Windows native execution.

## Published managed dependencies

| Package | Version | Declared license | Source from package metadata | Notices / original metadata |
| --- | --- | --- | --- | --- |
| Microsoft.NETCore.App.Runtime.win-x64 | 8.0.34 | MIT | [https://github.com/dotnet/runtime](https://github.com/dotnet/runtime) | [LICENSE.TXT](packages/Microsoft.NETCore.App.Runtime.win-x64_8.0.34/LICENSE.TXT); [THIRD-PARTY-NOTICES.TXT](packages/Microsoft.NETCore.App.Runtime.win-x64_8.0.34/THIRD-PARTY-NOTICES.TXT) |
| Avalonia | 11.3.14 | MIT | [https://github.com/AvaloniaUI/Avalonia/](https://github.com/AvaloniaUI/Avalonia/) | [licence.md](source-licenses/AvaloniaUI_Avalonia_ebc60563a2f1/licence.md); [NOTICE.md](source-licenses/AvaloniaUI_Avalonia_ebc60563a2f1/NOTICE.md) |
| Avalonia.Angle.Windows.Natives | 2.1.25547.20250602 | LICENSE | [https://github.com/AvaloniaUI/angle/](https://github.com/AvaloniaUI/angle/) | [LICENSE](packages/Avalonia.Angle.Windows.Natives_2.1.25547.20250602/LICENSE) |
| Avalonia.AvaloniaEdit | 11.4.1 | MIT | [https://github.com/AvaloniaUI/AvaloniaEdit/](https://github.com/AvaloniaUI/AvaloniaEdit/) | [LICENSE](source-licenses/AvaloniaUI_AvaloniaEdit_b56a35a5d483/LICENSE) |
| Avalonia.Controls.ColorPicker | 11.3.14 | MIT | [https://github.com/AvaloniaUI/Avalonia/](https://github.com/AvaloniaUI/Avalonia/) | [licence.md](source-licenses/AvaloniaUI_Avalonia_ebc60563a2f1/licence.md); [NOTICE.md](source-licenses/AvaloniaUI_Avalonia_ebc60563a2f1/NOTICE.md) |
| Avalonia.Desktop | 11.3.14 | MIT | [https://github.com/AvaloniaUI/Avalonia/](https://github.com/AvaloniaUI/Avalonia/) | [licence.md](source-licenses/AvaloniaUI_Avalonia_ebc60563a2f1/licence.md); [NOTICE.md](source-licenses/AvaloniaUI_Avalonia_ebc60563a2f1/NOTICE.md) |
| Avalonia.FreeDesktop | 11.3.14 | MIT | [https://github.com/AvaloniaUI/Avalonia/](https://github.com/AvaloniaUI/Avalonia/) | [licence.md](source-licenses/AvaloniaUI_Avalonia_ebc60563a2f1/licence.md); [NOTICE.md](source-licenses/AvaloniaUI_Avalonia_ebc60563a2f1/NOTICE.md) |
| Avalonia.Native | 11.3.14 | MIT | [https://github.com/AvaloniaUI/Avalonia/](https://github.com/AvaloniaUI/Avalonia/) | [licence.md](source-licenses/AvaloniaUI_Avalonia_ebc60563a2f1/licence.md); [NOTICE.md](source-licenses/AvaloniaUI_Avalonia_ebc60563a2f1/NOTICE.md) |
| Avalonia.ReactiveUI | 11.3.8 | MIT | [https://github.com/AvaloniaUI/Avalonia/](https://github.com/AvaloniaUI/Avalonia/) | [licence.md](source-licenses/AvaloniaUI_Avalonia_6dd9eb473b74/licence.md); [NOTICE.md](source-licenses/AvaloniaUI_Avalonia_6dd9eb473b74/NOTICE.md) |
| Avalonia.Remote.Protocol | 11.3.14 | MIT | [https://github.com/AvaloniaUI/Avalonia/](https://github.com/AvaloniaUI/Avalonia/) | [licence.md](source-licenses/AvaloniaUI_Avalonia_ebc60563a2f1/licence.md); [NOTICE.md](source-licenses/AvaloniaUI_Avalonia_ebc60563a2f1/NOTICE.md) |
| Avalonia.Skia | 11.3.14 | MIT | [https://github.com/AvaloniaUI/Avalonia/](https://github.com/AvaloniaUI/Avalonia/) | [licence.md](source-licenses/AvaloniaUI_Avalonia_ebc60563a2f1/licence.md); [NOTICE.md](source-licenses/AvaloniaUI_Avalonia_ebc60563a2f1/NOTICE.md) |
| Avalonia.Themes.Fluent | 11.3.14 | MIT | [https://github.com/AvaloniaUI/Avalonia/](https://github.com/AvaloniaUI/Avalonia/) | [licence.md](source-licenses/AvaloniaUI_Avalonia_ebc60563a2f1/licence.md); [NOTICE.md](source-licenses/AvaloniaUI_Avalonia_ebc60563a2f1/NOTICE.md) |
| Avalonia.Win32 | 11.3.14 | MIT | [https://github.com/AvaloniaUI/Avalonia/](https://github.com/AvaloniaUI/Avalonia/) | [licence.md](source-licenses/AvaloniaUI_Avalonia_ebc60563a2f1/licence.md); [NOTICE.md](source-licenses/AvaloniaUI_Avalonia_ebc60563a2f1/NOTICE.md) |
| Avalonia.X11 | 11.3.14 | MIT | [https://github.com/AvaloniaUI/Avalonia/](https://github.com/AvaloniaUI/Avalonia/) | [licence.md](source-licenses/AvaloniaUI_Avalonia_ebc60563a2f1/licence.md); [NOTICE.md](source-licenses/AvaloniaUI_Avalonia_ebc60563a2f1/NOTICE.md) |
| CommunityToolkit.Mvvm | 8.4.0 | MIT | [https://github.com/CommunityToolkit/dotnet](https://github.com/CommunityToolkit/dotnet) | [License.md](packages/CommunityToolkit.Mvvm_8.4.0/License.md); [ThirdPartyNotices.txt](packages/CommunityToolkit.Mvvm_8.4.0/ThirdPartyNotices.txt) |
| Dock.Avalonia | 11.3.0.2 | MIT | [https://github.com/wieslawsoltes/Dock](https://github.com/wieslawsoltes/Dock) | [LICENSE.TXT](source-licenses/wieslawsoltes_Dock_8f9750c1459c/LICENSE.TXT) |
| Dock.Controls.ProportionalStackPanel | 11.3.0.2 | MIT | [https://github.com/wieslawsoltes/Dock](https://github.com/wieslawsoltes/Dock) | [LICENSE.TXT](source-licenses/wieslawsoltes_Dock_8f9750c1459c/LICENSE.TXT) |
| Dock.Controls.Recycling | 11.3.0.2 | MIT | [https://github.com/wieslawsoltes/Dock](https://github.com/wieslawsoltes/Dock) | [LICENSE.TXT](source-licenses/wieslawsoltes_Dock_8f9750c1459c/LICENSE.TXT) |
| Dock.Controls.Recycling.Model | 11.3.0.2 | MIT | [https://github.com/wieslawsoltes/Dock](https://github.com/wieslawsoltes/Dock) | [LICENSE.TXT](source-licenses/wieslawsoltes_Dock_8f9750c1459c/LICENSE.TXT) |
| Dock.MarkupExtension | 11.3.0.2 | MIT | [https://github.com/wieslawsoltes/Dock](https://github.com/wieslawsoltes/Dock) | [LICENSE.TXT](source-licenses/wieslawsoltes_Dock_8f9750c1459c/LICENSE.TXT) |
| Dock.Model | 11.3.0.2 | MIT | [https://github.com/wieslawsoltes/Dock](https://github.com/wieslawsoltes/Dock) | [LICENSE.TXT](source-licenses/wieslawsoltes_Dock_8f9750c1459c/LICENSE.TXT) |
| Dock.Model.Mvvm | 11.3.0.2 | MIT | [https://github.com/wieslawsoltes/Dock](https://github.com/wieslawsoltes/Dock) | [LICENSE.TXT](source-licenses/wieslawsoltes_Dock_8f9750c1459c/LICENSE.TXT) |
| Dock.Settings | 11.3.0.2 | MIT | [https://github.com/wieslawsoltes/Dock](https://github.com/wieslawsoltes/Dock) | [LICENSE.TXT](source-licenses/wieslawsoltes_Dock_8f9750c1459c/LICENSE.TXT) |
| DynamicData | 8.4.1 | MIT | [https://github.com/reactiveui/DynamicData](https://github.com/reactiveui/DynamicData) | [LICENSE](packages/DynamicData_8.4.1/LICENSE/LICENSE) |
| ELFSharp | 2.17.3 | MIT | [http://elfsharp.it/](http://elfsharp.it/) | [LICENSE](packages/ELFSharp_2.17.3/LICENSE) |
| HarfBuzzSharp | 8.3.1.1 | MIT | [https://go.microsoft.com/fwlink/?linkid=868515](https://go.microsoft.com/fwlink/?linkid=868515) | [LICENSE.txt](packages/HarfBuzzSharp_8.3.1.1/LICENSE.txt) |
| HarfBuzzSharp.NativeAssets.Win32 | 8.3.1.1 | MIT | [https://go.microsoft.com/fwlink/?linkid=868515](https://go.microsoft.com/fwlink/?linkid=868515) | [LICENSE.txt](packages/HarfBuzzSharp.NativeAssets.Win32_8.3.1.1/LICENSE.txt); [THIRD-PARTY-NOTICES.txt](packages/HarfBuzzSharp.NativeAssets.Win32_8.3.1.1/THIRD-PARTY-NOTICES.txt) |
| MicroCom.Runtime | 0.11.0 | MIT | [https://github.com/kekekeks/MicroCom](https://github.com/kekekeks/MicroCom) | [LICENSE](source-licenses/kekekeks_MicroCom_master/LICENSE) |
| ReactiveUI | 20.1.1 | MIT | [https://github.com/reactiveui/reactiveui](https://github.com/reactiveui/reactiveui) | [LICENSE](packages/ReactiveUI_20.1.1/LICENSE/LICENSE) |
| ReactiveUI.Fody | 19.5.41 | MIT | [https://github.com/reactiveui/reactiveui](https://github.com/reactiveui/reactiveui) | [LICENSE](packages/ReactiveUI.Fody_19.5.41/LICENSE/LICENSE) |
| SkiaSharp | 2.88.9 | MIT | [https://github.com/mono/SkiaSharp](https://github.com/mono/SkiaSharp) | [LICENSE.txt](packages/SkiaSharp_2.88.9/LICENSE.txt); [THIRD-PARTY-NOTICES.txt](packages/SkiaSharp_2.88.9/THIRD-PARTY-NOTICES.txt) |
| SkiaSharp.NativeAssets.Win32 | 2.88.9 | MIT | [https://github.com/mono/SkiaSharp](https://github.com/mono/SkiaSharp) | [LICENSE.txt](packages/SkiaSharp.NativeAssets.Win32_2.88.9/LICENSE.txt); [THIRD-PARTY-NOTICES.txt](packages/SkiaSharp.NativeAssets.Win32_2.88.9/THIRD-PARTY-NOTICES.txt) |
| Splat | 15.1.1 | MIT | [https://github.com/reactiveui/splat](https://github.com/reactiveui/splat) | [LICENSE](packages/Splat_15.1.1/LICENSE/LICENSE) |
| System.IO.Pipelines | 8.0.0 | MIT | [https://github.com/dotnet/runtime](https://github.com/dotnet/runtime) | [LICENSE.TXT](packages/System.IO.Pipelines_8.0.0/LICENSE.TXT); [THIRD-PARTY-NOTICES.TXT](packages/System.IO.Pipelines_8.0.0/THIRD-PARTY-NOTICES.TXT) |
| System.Reactive | 6.0.1 | MIT | [https://github.com/dotnet/reactive](https://github.com/dotnet/reactive) | [LICENSE](source-licenses/dotnet_reactive_1cfc6465d1c9/LICENSE) |
| Tmds.DBus.Protocol | 0.21.3 | MIT | [https://github.com/tmds/Tmds.DBus.git](https://github.com/tmds/Tmds.DBus.git) | [COPYING](source-licenses/tmds_Tmds.DBus_8cb04f66c330/COPYING) |

## Upstream native core and embedded source acknowledgments

`mesen-upstream/Mesen_AboutWindow_original.cs.txt` is the unmodified upstream acknowledgment source. `Inline_third_party_notices.txt` preserves complete copyright/license comment blocks found in the upstream Utilities, Lua, SevenZip, DirectXTK, and UI third-party directories; source paths identify each excerpt. The complete upstream and modified source distribution retains the surrounding original files.

`inventory.json` records exact repository commits, selected published assets, and notice provenance. `SHA256SUMS.txt` fingerprints the notice files.
