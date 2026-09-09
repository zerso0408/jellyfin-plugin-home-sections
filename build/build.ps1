<#
.SYNOPSIS
    Builds Jellyfin.Plugin.HomeScreenSections for Jellyfin 12 and produces an installable ZIP.

.DESCRIPTION
    Runs `dotnet publish -c Release` for JellyfinVersion 12.0.0 (net10.0), then stages the same set of
    files upstream ships in its Release-12.0.0.zip plus a generated meta.json into:

      dist/HomeScreenSections_<Version>/          <- copy this folder to the server plugins dir
      dist/home-screen-sections_<Version>.zip     <- files at the archive root

    The version is read from src/Jellyfin.Plugin.HomeScreenSections/Properties/AssemblyInfo.cs so the
    assembly, the folder name and meta.json can never drift apart. The plugin version also cache busts
    the injected home-screen-sections.js/.css, so bump AssemblyVersion there whenever the fork changes.

.EXAMPLE
    ./build/build.ps1
    ./build/build.ps1 -Configuration Debug
#>
[CmdletBinding()]
param(
    [string]$Configuration = "Release",
    [string]$JellyfinVersion = "12.0.0",
    [string]$TargetFramework = "net10.0",
    [string]$TargetAbi = "12.0.0.0"
)

$ErrorActionPreference = "Stop"
$PluginName = "HomeScreenSections"
$AssemblyName = "Jellyfin.Plugin.HomeScreenSections"
$PluginGuid = "b8298e01-2697-407a-b44d-aa8dc795e850"

$repoRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repoRoot "src/$AssemblyName/$AssemblyName.csproj"
$assemblyInfo = Join-Path $repoRoot "src/$AssemblyName/Properties/AssemblyInfo.cs"

$match = [regex]::Match((Get-Content $assemblyInfo -Raw), 'AssemblyVersion\("([^"]+)"\)')
if (-not $match.Success) { throw "Could not read AssemblyVersion from $assemblyInfo" }
$Version = $match.Groups[1].Value

$publishDir = Join-Path $repoRoot "artifacts/publish"
$distRoot = Join-Path $repoRoot "dist"
$stageDir = Join-Path $distRoot "${PluginName}_${Version}"
$zipPath = Join-Path $distRoot ("home-screen-sections_{0}.zip" -f $Version)

Write-Host "==> Cleaning" -ForegroundColor Cyan
Remove-Item -Recurse -Force $publishDir, $stageDir, $zipPath -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force -Path $publishDir, $stageDir | Out-Null

Write-Host "==> dotnet publish ($Configuration, Jellyfin $JellyfinVersion, $TargetFramework, v$Version)" -ForegroundColor Cyan
dotnet publish $project `
    -c $Configuration `
    -f $TargetFramework `
    -p:JellyfinVersion=$JellyfinVersion `
    -p:Version=$Version `
    -p:FileVersion=$Version `
    -o $publishDir
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }

# Same payload upstream ships: the plugin assembly, its deps manifest, symbols and the logo. Everything
# else (Jellyfin.*, SkiaSharp, Newtonsoft.Json) is provided by the server.
$payload = @(
    "$AssemblyName.dll",
    "$AssemblyName.deps.json",
    "$AssemblyName.pdb",
    "logo.png"
)

foreach ($file in $payload) {
    $source = Join-Path $publishDir $file
    if (-not (Test-Path $source)) { throw "Expected file not found in publish output: $source" }
    Copy-Item $source $stageDir
}

Write-Host "==> Generating meta.json" -ForegroundColor Cyan
$timestamp = (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ")
$meta = [ordered]@{
    category    = "General"
    guid        = $PluginGuid
    name        = "Home Screen Sections"
    description = "Dynamic, Netflix style home screen sections for Jellyfin."
    owner       = "IAmParadox27"
    overview    = "Server provided home screen sections."
    targetAbi   = $TargetAbi
    framework   = $TargetFramework
    timestamp   = $timestamp
    version     = $Version
    changelog   = ""
    status      = "Active"
    autoUpdate  = $false
}
$metaJson = $meta | ConvertTo-Json -Depth 5
[System.IO.File]::WriteAllText(
    (Join-Path $stageDir "meta.json"),
    $metaJson,
    (New-Object System.Text.UTF8Encoding($false)))

Write-Host "==> Packing ZIP (files at archive root)" -ForegroundColor Cyan
Compress-Archive -Path (Join-Path $stageDir '*') -DestinationPath $zipPath -Force

$sha = (Get-FileHash -Algorithm SHA256 $zipPath).Hash.ToLower()
Write-Host ""
Write-Host "Done." -ForegroundColor Green
Write-Host "  Folder : $stageDir"
Write-Host "  ZIP    : $zipPath"
Write-Host "  SHA256 : $sha"
Write-Host ""
Write-Host "Deploy:" -ForegroundColor Yellow
Write-Host "  Replace the existing HomeScreenSections plugin folder on the server, then restart Jellyfin."
Write-Host "  PluginPages and FileTransformation must stay installed."
