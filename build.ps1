param(
    [string]$PlayniteDir = (Join-Path $env:USERPROFILE 'Pictures\Playnite'),
    [string]$OutputDir = (Join-Path $PSScriptRoot 'bin'),
    [string]$Compiler = '',
    [switch]$Test
)
$ErrorActionPreference = 'Stop'
if (-not $Compiler) {
    $Compiler = @(
        "$env:ProgramFiles\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe",
        "${env:ProgramFiles(x86)}\Microsoft Visual Studio\2019\Community\MSBuild\Current\Bin\Roslyn\csc.exe"
    ) | Where-Object {Test-Path -LiteralPath $_} | Select-Object -First 1
}
if (-not $Compiler) {throw 'Pass -Compiler with the path to an existing Roslyn csc.exe.'}
$refs = Join-Path ${env:ProgramFiles(x86)} 'Reference Assemblies\Microsoft\Framework\.NETFramework\v4.6.2'
$sdk = Join-Path $PlayniteDir 'Playnite.SDK.dll'
if (!(Test-Path -LiteralPath $sdk) -or !(Test-Path -LiteralPath $refs)) {throw 'Playnite SDK or .NET Framework 4.6.2 targeting pack not found.'}
$null = New-Item -Path $OutputDir -ItemType Directory -Force
$OutputDir = (Resolve-Path -LiteralPath $OutputDir).Path
$argsCommon = @('/nologo','/noconfig','/nostdlib+','/deterministic+','/optimize+','/warn:4',"/r:$sdk")
foreach ($ref in 'mscorlib','System','System.Core','System.Xaml','WindowsBase','PresentationCore','PresentationFramework','System.Xml') {
    $argsCommon += "/r:$refs\$ref.dll"
}
$files = @(Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' -File | Sort-Object Name | ForEach-Object { $_.FullName })
$dll = Join-Path $OutputDir 'MetadataMixer.dll'
& $Compiler @argsCommon /target:library "/out:$dll" @files
if ($LASTEXITCODE -ne 0) {throw 'Build failed.'}
if ($Test) {
    $exe = Join-Path $OutputDir 'MixerTests.exe'
    & $Compiler @argsCommon /target:exe /platform:x86 "/out:$exe" "/r:$dll" (Join-Path $PSScriptRoot 'Tests\MixerTests.cs')
    if ($LASTEXITCODE -ne 0) {throw 'Test build failed.'}
    Copy-Item -LiteralPath $sdk -Destination $OutputDir -Force
    & $exe $PlayniteDir
    if ($LASTEXITCODE -ne 0) {throw 'Tests failed.'}
}
$staging = Join-Path $OutputDir 'MetadataMixer'
$null = New-Item -ItemType Directory -Path $staging -Force
Copy-Item -LiteralPath $dll,(Join-Path $PSScriptRoot 'extension.yaml'),(Join-Path $PSScriptRoot 'icon.png') -Destination $staging -Force
& (Join-Path $PlayniteDir 'Toolbox.exe') pack $staging $OutputDir
if ($LASTEXITCODE -ne 0) {throw 'Playnite Toolbox packaging failed.'}
