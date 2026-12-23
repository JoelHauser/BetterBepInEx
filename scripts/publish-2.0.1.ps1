<#
.SYNOPSIS
    Replaces the 2.0.1 pre-release with the full release: new zip, tag and notes.

.DESCRIPTION
    Run it from the release-2.0.1 branch, after pack.ps1 and a look at the menu in game.
#>
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$zip = Join-Path $root 'releases\BetterBepInEx_V2.0.1-SPT5.0.zip'
$dll = Join-Path $root 'src\BetterBepInEx\bin\Release\BetterBepInEx.dll'
$repo = 'JoelHauser/BetterBepInEx'

if (-not (Test-Path $zip) -or -not (Test-Path $dll)) { throw 'Run scripts\pack.ps1 first.' }
# The build before language support has the same version number and zip name.
if (-not [System.Text.Encoding]::ASCII.GetString([System.IO.File]::ReadAllBytes($dll)).Contains('MenuLangFile')) {
    throw 'This build has no language support. Pull release-2.0.1 and run pack.ps1 again.'
}
function Invoke-Step([scriptblock]$step) { & $step; if ($LASTEXITCODE -ne 0) { throw "Failed: $step" } }

Invoke-Step { git -C $root tag -f v2.0.1 }
Invoke-Step { git -C $root push -f origin refs/tags/v2.0.1 }
Invoke-Step { gh release upload v2.0.1 $zip -R $repo --clobber }
Invoke-Step { gh release edit v2.0.1 -R $repo --prerelease=false --latest=false --notes-file (Join-Path $PSScriptRoot 'notes-2.0.1.md') }
Write-Host 'Published https://github.com/JoelHauser/BetterBepInEx/releases/tag/v2.0.1' -ForegroundColor Green
