<#
.SYNOPSIS
    Directory.Build.props のバージョンと GitHub Release の ZIP から WinGet マニフェストを更新します。
#>
param(
    [string]$Version,
    [string]$ZipPath
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot

if ([string]::IsNullOrWhiteSpace($Version)) {
    [xml]$props = Get-Content (Join-Path $repoRoot "Directory.Build.props") -Encoding UTF8
    $Version = $props.Project.PropertyGroup.VersionPrefix | Where-Object { $_ } | Select-Object -First 1
}

$url = "https://github.com/harunyan/MonitorControl/releases/download/$Version/MonitorControl-$Version-win-x64-fd.zip"

if ([string]::IsNullOrWhiteSpace($ZipPath)) {
    $tempZip = Join-Path $env:TEMP "MonitorControl-$Version-win-x64-fd.zip"
    Write-Host "Downloading $url ..."
    Invoke-WebRequest -Uri $url -OutFile $tempZip
    $sha256 = (Get-FileHash -Path $tempZip -Algorithm SHA256).Hash.ToUpperInvariant()
    Remove-Item $tempZip -Force -ErrorAction SilentlyContinue
}
else {
    $sha256 = (Get-FileHash -Path $ZipPath -Algorithm SHA256).Hash.ToUpperInvariant()
}

$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$wingetDir = Join-Path $repoRoot "packaging\winget"
Get-ChildItem $wingetDir -Filter "*.yaml" | ForEach-Object {
    $content = [System.IO.File]::ReadAllText($_.FullName, $utf8NoBom)
    $content = $content -replace "PackageVersion:\s*.*", "PackageVersion: $Version"
    $content = $content -replace "InstallerUrl:\s*.*", "InstallerUrl: $url"
    $content = $content -replace "InstallerSha256:\s*.*", "InstallerSha256: $sha256"
    [System.IO.File]::WriteAllText($_.FullName, $content, $utf8NoBom)
}

Write-Host "Updated WinGet manifests for Veris.MoniCon v$Version (SHA256: $sha256)"
