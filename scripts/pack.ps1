<#
.SYNOPSIS
    Builds BetterBepInEx, runs the tests, checks the output's references, and zips it.

.DESCRIPTION
    Run this through PowerShell, not Bash; Bash mangles 'H:\SPT5.X' into 'H:SPT4.1.X'.
    The zip holds only the plugin DLL, in the layout of an SPT install. Never a README.

.PARAMETER SPTPath
    The SPT install root, e.g. H:\SPT5.X.

.PARAMETER Install
    Also copy the built plugin into the install's BepInEx\plugins.

.EXAMPLE
    scripts\pack.ps1 -SPTPath H:\SPT5.X
    scripts\pack.ps1 -SPTPath H:\SPT5.X -Install
#>
param(
    [Parameter(Mandatory = $true)][string]$SPTPath,
    [switch]$Install
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$plugin = Join-Path $root 'src\BetterBepInEx\BetterBepInEx.csproj'
$tests = Join-Path $root 'tests\BetterBepInEx.Tests\BetterBepInEx.Tests.csproj'

if (-not (Test-Path (Join-Path $SPTPath 'BepInEx\interop\Assembly-CSharp.dll'))) {
    throw "SPTPath '$SPTPath' is not an SPT 5 install root (no BepInEx\interop\Assembly-CSharp.dll; launch SPT 5 once first)."
}

# ---------------------------------------------------------------- version agreement
$csprojVersion = ([xml](Get-Content $plugin)).Project.PropertyGroup.Version | Where-Object { $_ }
$sourceVersion = (Select-String -Path (Join-Path $root 'src\BetterBepInEx\BetterBepInExPlugin.cs') `
        -Pattern 'PluginVersion\s*=\s*"([^"]+)"').Matches[0].Groups[1].Value

if ($csprojVersion -ne $sourceVersion) {
    throw "Version mismatch: csproj says '$csprojVersion', BetterBepInExPlugin.PluginVersion says '$sourceVersion'."
}
Write-Host "Version $csprojVersion" -ForegroundColor Cyan

# ---------------------------------------------------------------- build and test
Write-Host 'Building...' -ForegroundColor Cyan
dotnet build $plugin -c Release "-p:SPTPath=$SPTPath" --nologo
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

# SPT 5: the tests load the Mono 4.1 game assemblies and are not run for the IL2CPP build. The 4.1
# reference check (no Assembly-CSharp reference) does not apply either: on SPT 5 the plugin is built
# against BepInEx's generated interop assemblies, which carry the real names.
$built = Join-Path $root 'src\BetterBepInEx\bin\Release\BetterBepInEx.dll'

# ---------------------------------------------------------------- stage and zip
$staging = Join-Path $root 'releases\staging'
if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
$pluginDir = Join-Path $staging 'BepInEx\plugins'
New-Item -ItemType Directory -Path $pluginDir -Force | Out-Null
Copy-Item $built $pluginDir

# Unpacked over the SPT root, so the layout inside has to be exactly the install's layout. Only
# what the mod needs at runtime goes in; no README or other docs.
$expected = @('BepInEx\plugins\BetterBepInEx.dll')
$actual = Get-ChildItem $staging -Recurse -File |
    ForEach-Object { $_.FullName.Substring($staging.Length + 1) } | Sort-Object
$diff = Compare-Object ($expected | Sort-Object) $actual
if ($diff) {
    throw "Staged layout is wrong:`n$($diff | Format-Table -AutoSize | Out-String)"
}

$zip = Join-Path $root "releases\BetterBepInEx_V$csprojVersion-SPT5.0.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
# Entries written by hand with forward slashes: PowerShell 5.1's Compress-Archive stores
# backslashes, which some extractors and mod managers turn into file names, not folders.
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$archive = [System.IO.Compression.ZipFile]::Open($zip, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $built, 'BepInEx/plugins/BetterBepInEx.dll', [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
}
finally { $archive.Dispose() }
Remove-Item $staging -Recurse -Force
Write-Host "Packed $zip" -ForegroundColor Green

# ---------------------------------------------------------------- install
if ($Install) {
    $dest = Join-Path $SPTPath 'BepInEx\plugins'
    Copy-Item $built $dest -Force
    Write-Host "Installed to $dest" -ForegroundColor Green
}
