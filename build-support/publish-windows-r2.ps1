param(
    [Parameter(Mandatory=$true)][string]$SourceRoot,
    [Parameter(Mandatory=$true)][string]$OutputDirectory,
    [string]$NuGetSource = 'https://api.nuget.org/v3/index.json'
)
$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:AVALONIA_TELEMETRY_OPTOUT = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$env:DOTNET_CLI_USE_MSBUILD_SERVER = '0'
$env:MSBUILDDISABLENODEREUSE = '1'
$mesenR2Source = (Resolve-Path -LiteralPath $SourceRoot).Path
$mesenR2Deps = Join-Path $mesenR2Source 'build-support/Dependencies.zip'
$mesenR2Native = Join-Path $mesenR2Source 'build-support/native/windows/librashader.dll'
$mesenR2Targets = Join-Path $mesenR2Source 'build-support/PortableWin.targets'

# Same pinned SHA-256 values as verify_dependencies.py and verify_librashader.py.
if ((Get-FileHash -LiteralPath $mesenR2Deps -Algorithm SHA256).Hash.ToLowerInvariant() -ne '8ed7c11111ee6db28a77be04d56e3042230af1f9c27657f636039d31ebc0064b') {
    throw 'Official 2.2.1 native core archive SHA-256 mismatch.'
}
$mesenR2NativeHashes = @{
    'librashader.dll' = '1890f647c7fbe52d4cc591526db24367caca284996855c4565c6003c7e46f8cc'
    'msvcp140.dll' = '0f885b509a685d2bbfa652fed26b5fb31d88fbdab0a978c641d1c7b8aa460aa9'
    'vcruntime140.dll' = 'd5e4d9a3e835fa679450145d6a7d94e36573a509317111904d9b3712c30d9066'
    'vcruntime140_1.dll' = '1f2d41c4aa5db0bc33ebf7b66d72943a817d7ce6cbe880502a9403823633093f'
    'D3DX9_43.dll' = '36b84dfa0ef9d3ff3549a7ad54d2a8032bd22c879219ee1a959137c4ef8786c4'
    'D3DCompiler_43.dll' = 'ffedb064adc25328b24dcf145b04045a867a5574c931516d7845babf2a08937f'
    'dxcompiler.dll' = '0689e2fee0a1c9df8662a59680469f24e2a3ad7ce6bbbcc9284f7a83172bfc59'
    'dxil.dll' = '64be2368211d257a038a7d4ea6bb3e24c878eb8d588c7b8414fccf759b69c2ac'
}
foreach ($mesenR2NativeName in $mesenR2NativeHashes.Keys) {
    $mesenR2NativePath = Join-Path (Split-Path -Parent $mesenR2Native) $mesenR2NativeName
    if ((Get-FileHash -LiteralPath $mesenR2NativePath -Algorithm SHA256).Hash.ToLowerInvariant() -ne $mesenR2NativeHashes[$mesenR2NativeName]) {
        throw "Pinned native runtime SHA-256 mismatch: $mesenR2NativeName"
    }
}

& dotnet publish (Join-Path $mesenR2Source 'UI/UI.csproj') `
    -c Release -r win-x64 --self-contained true `
    '-p:PublishAot=false' '-p:PublishSingleFile=false' '-p:OptimizeUi=true' `
    '-p:UseSharedCompilation=false' '-p:RestoreDisableParallel=true' '-m:1' `
    "-p:RestoreSources=$NuGetSource" `
    "-p:SolutionDir=$mesenR2Source/" `
    "-p:CustomAfterMicrosoftCommonTargets=$mesenR2Targets" `
    "-p:MesenDependenciesArchive=$mesenR2Deps" `
    -o $OutputDirectory
if ($LASTEXITCODE -ne 0) { throw 'Windows x64 publish failed.' }

foreach ($mesenR2Folder in @('shaders', 'THIRD_PARTY_NOTICES')) {
    $mesenR2Destination = Join-Path $OutputDirectory $mesenR2Folder
    New-Item -ItemType Directory -Path $mesenR2Destination -Force | Out-Null
    Get-ChildItem -LiteralPath (Join-Path $mesenR2Source $mesenR2Folder) -Force | Copy-Item -Destination $mesenR2Destination -Recurse -Force
}
foreach ($mesenR2NativeName in $mesenR2NativeHashes.Keys) {
    Copy-Item -LiteralPath (Join-Path (Split-Path -Parent $mesenR2Native) $mesenR2NativeName) -Destination (Join-Path $OutputDirectory $mesenR2NativeName) -Force
}
foreach ($mesenR2Name in @('LICENSE','SOURCE_NOTICE_KO.txt','README_KO_R2.txt','QA_KO_R2.txt')) {
    $mesenR2Notice = Join-Path $mesenR2Source $mesenR2Name
    if (Test-Path -LiteralPath $mesenR2Notice) { Copy-Item -LiteralPath $mesenR2Notice -Destination $OutputDirectory -Force }
}
$mesenR2Settings = Join-Path $OutputDirectory 'settings.json'
if (-not (Test-Path -LiteralPath $mesenR2Settings)) {
    Copy-Item -LiteralPath (Join-Path $mesenR2Source 'build-support/default-settings.json') -Destination $mesenR2Settings
}
