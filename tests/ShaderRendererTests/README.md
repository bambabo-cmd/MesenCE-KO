# Production shader renderer regression

This test links the actual `UI/Controls/ShaderRenderer.cs`,
`UI/Utilities/ShaderPreset.cs`, `UI/Utilities/ShaderRuntime.cs`,
`UI/Utilities/ShaderImage.cs`, and `UI/Utilities/SlangShader.cs` files. The application configuration and emulator
frame structure are small test stubs. Rendering uses a real surfaceless EGL
context and the actual production OpenGL callbacks, with a deterministic color
test image. It does not require game ROMs or a desktop/X server.

With .NET 8 SDK and Mesa EGL available, from the source root:

```sh
AVALONIA_TELEMETRY_OPTOUT=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 dotnet build tests/ShaderRendererTests/ShaderRendererTests.csproj -c Release --source https://api.nuget.org/v3/index.json
LIBGL_ALWAYS_SOFTWARE=true EGL_PLATFORM=surfaceless dotnet tests/ShaderRendererTests/bin/Release/net8.0/ShaderRendererTests.dll "$PWD"
LIBGL_ALWAYS_SOFTWARE=true EGL_PLATFORM=surfaceless dotnet tests/ShaderRendererTests/bin/Release/net8.0/ShaderRendererTests.dll "$PWD" --es
```

The tests cover all shipped presets parsing and all unique GLSL programs
compiling/linking, output orientation, the 14-pass Real CRT pipeline, float
targets, parameter changes, deterministic redraw, phosphor decay, preserved
output on a failed preset, explicit history reset, preset save/load, and invalid
preset rejection. The reports identify the actual GL backend and renderer.

R2 also checks the attached CRT Mattias shader, `#reference` inheritance with
relative includes and LUT paths, parameter overrides, straight-alpha PNG and
raw/RLE TGA images, independent source/LUT mipmaps, sRGB intermediate targets,
Prev/Prev1 frame history, reset followed by paused repaints and new frames,
RetroArch scale precedence, and retaining the previous GPU pipeline when a LUT
or referenced file is missing. The parser limit is 64 GLSL passes.

## Optional native Slang checks

Obtain a Linux librashader build exporting the OpenGL C API, verify its origin
and hash, and put `librashader.so` beside the built test DLL. The release QA used
the Mesen fork at commit `01febce641d9e97ff99bfa266bcb17343609e296`
(ABI 2 / API 5), SHA-256
`d3a01ad5611708cfe667afc89de832162e4e9ae8cd186687df0047fab06ea1a8`.
The Windows release uses the independently verified upstream 0.12 DLL; the
Linux test library and the Windows release binary are different builds.

```sh
LIBGL_ALWAYS_SOFTWARE=true EGL_PLATFORM=surfaceless dotnet tests/ShaderRendererTests/bin/Release/net8.0/ShaderRendererTests.dll "$PWD" --slang
LIBGL_ALWAYS_SOFTWARE=true EGL_PLATFORM=surfaceless dotnet tests/ShaderRendererTests/bin/Release/net8.0/ShaderRendererTests.dll "$PWD" --es --slang
```

Native checks exercise parameter updates, saved `#reference` presets, standalone
`.slang` sources, frame count, output orientation, initial empty history, history
reset, failed candidate rollback, and returning to GLSL. Add
`--slang-mattias /path/to/shaders_slang/crt/crt-mattias.slangp` to render the real
RetroArch Slang shader and verify its curvature parameter.

## Optional copied RetroArch folder checks

Add `--external-root /path/to/glsl-shaders` to either GL command above. The folder
must contain the complete upstream hierarchy and dependencies for these presets:

- `crt/crt-royale.glslp` (12 passes and 6 LUTs)
- `crt/crt-easymode-halation.glslp` (5 passes with sRGB targets)
- `crt/crt-lottes.glslp`
- `handheld/lcd-grid-v2.glslp`
- `motionblur/mix_frames.glslp` (previous-frame input)
- `ntsc/ntsc-adaptive.glslp` (2 passes)

These optional upstream test folders are not redistributed with this source
package. Shader discovery and native Windows packaging have separate checks.

## Evidence

Successful runs write `results/gl33/report.json` or `results/es3/report.json`.
Each report records production source hashes, the actual driver and API version,
the executed checks, and the native Slang library hash when enabled. A failed
run exits nonzero and does not replace the previous successful JSON report;
check exit status and report timestamp before treating a report as current.
`mattias-before.png`, `mattias-flat.png`, and `mattias-curved.png` are lossless
captures of the actual framebuffer with the GL row order corrected for PNG.

Linux Mesa results establish shader pipeline behavior; they do not establish
native Windows GPU driver, compositor, display switching, or window interaction
compatibility. The verification images are GPU-rendered test patterns, not
screenshots of a running game or of the Windows application.
