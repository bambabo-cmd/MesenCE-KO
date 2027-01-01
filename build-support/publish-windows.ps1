param(
    [Parameter(Mandatory=$true)][string]$SourceRoot,
    [Parameter(Mandatory=$true)][string]$OutputDirectory,
    [Parameter(Mandatory=$true)][string]$DependenciesArchive
)
$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$env:DOTNET_CLI_USE_MSBUILD_SERVER = '0'
$env:MSBUILDDISABLENODEREUSE = '1'
$source = (Resolve-Path -LiteralPath $SourceRoot).Path
$deps = (Resolve-Path -LiteralPath $DependenciesArchive).Path
$target = Join-Path $PSScriptRoot 'PortableWin.targets'
$expectedDepsHash = '8ed7c11111ee6db28a77be04d56e3042230af1f9c27657f636039d31ebc0064b'
if ((Get-FileHash -LiteralPath $deps -Algorithm SHA256).Hash.ToLowerInvariant() -ne $expectedDepsHash) {
    throw 'Dependencies.zip SHA-256 mismatch; refusing to build.'
}
& dotnet publish (Join-Path $source 'UI/UI.csproj') `
    -c Release -r win-x64 --self-contained true `
    '-p:PublishAot=false' '-p:PublishSingleFile=false' '-p:OptimizeUi=true' `
    '-p:UseSharedCompilation=false' `
    '-p:RestoreSources=https://api.nuget.org/v3/index.json' `
    "-p:SolutionDir=$source/" `
    "-p:CustomAfterMicrosoftCommonTargets=$target" `
    "-p:MesenDependenciesArchive=$deps" `
    -o $OutputDirectory
if ($LASTEXITCODE -ne 0) { throw 'Windows x64 build failed.' }
Copy-Item -LiteralPath (Join-Path $source 'shaders') -Destination $OutputDirectory -Recurse -Force
Copy-Item -LiteralPath (Join-Path $source 'THIRD_PARTY_NOTICES') -Destination $OutputDirectory -Recurse -Force
foreach ($name in @('LICENSE','README_KO_R1.txt','QA_KO_R1.txt','SOURCE_NOTICE_KO.txt')) {
    Copy-Item -LiteralPath (Join-Path $source $name) -Destination $OutputDirectory -Force
}
$settings = Join-Path $OutputDirectory 'settings.json'
if (-not (Test-Path -LiteralPath $settings)) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'default-settings.json') -Destination $settings
}
