<#
.SYNOPSIS
    Zips one language add-on, e.g. lang\ru.txt, on its own. Needs no SPT install.

.DESCRIPTION
    The zip holds only the text file, laid out to unzip over the SPT root, next to the menu.

.EXAMPLE
    scripts\pack-lang.ps1 -Code ru -Name Russian -Version 1.0.0
#>
param(
    [Parameter(Mandatory = $true)][string]$Code,
    [Parameter(Mandatory = $true)][string]$Name,
    [Parameter(Mandatory = $true)][string]$Version
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$file = Join-Path $root "lang\$Code.txt"
if (-not (Test-Path $file)) { throw "No $file." }

$releases = Join-Path $root 'releases'
New-Item -ItemType Directory -Path $releases -Force | Out-Null
$zip = Join-Path $releases "BetterBepInEx-${Name}_V$Version.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
# Forward slashes, as in pack.ps1.
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$archive = [System.IO.Compression.ZipFile]::Open($zip, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file, "BepInEx/plugins/BetterBepInEx/lang/$Code.txt", [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
}
finally { $archive.Dispose() }
Write-Host "Packed $zip" -ForegroundColor Green
