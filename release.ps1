# Publishes a new version: sets the version, builds, commits, tags and creates a GitHub release.
# Everyone with KLAVASUCKER installed gets it automatically within 6 hours (or on next start).
#   .\release.ps1 -Version 0.2.1 -Notes "Что нового"
param(
    [Parameter(Mandatory = $true)][string]$Version,
    [string]$Notes = ""
)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
Set-Location $root

if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "Version must look like 0.2.1" }
if (git tag --list "v$Version") { throw "Tag v$Version already exists" }

# 1. version in the code
$inst = "$root\src\Installer.cs"
$code = [IO.File]::ReadAllText($inst)
$code = [regex]::Replace($code, 'public const string Version = "[^"]+";', "public const string Version = `"$Version`";")
[IO.File]::WriteAllText($inst, $code, (New-Object Text.UTF8Encoding $true))

# 2. build + self-test
& "$root\build.ps1"
if ($LASTEXITCODE) { throw "build failed" }
$res = "$root\build\selftest.txt"
$p = Start-Process "$root\KLAVASUCKER.exe" -ArgumentList '--selftest', $res -Wait -PassThru
if ($p.ExitCode -ne 0) { Get-Content $res; throw "self-test failed" }

# 3. checksum the updater verifies
$hash = (Get-FileHash "$root\KLAVASUCKER.exe" -Algorithm SHA256).Hash.ToLower()
$sha = "$root\build\KLAVASUCKER.exe.sha256"
[IO.File]::WriteAllText($sha, "$hash  KLAVASUCKER.exe`n")

# 4. git + GitHub release (git writes warnings to stderr; PowerShell 5 must not treat them as errors)
$ErrorActionPreference = 'Continue'
function Run([string]$what) { if ($LASTEXITCODE) { throw "$what failed" } }
git add -A 2>$null
git diff --cached --quiet
if ($LASTEXITCODE) { git commit -q -m "Release v$Version" 2>$null; Run "git commit" }
git tag "v$Version"; Run "git tag"
git push -q origin HEAD --tags 2>$null; Run "git push"
if (-not $Notes) { $Notes = "KLAVASUCKER $Version" }
gh release create "v$Version" "$root\KLAVASUCKER.exe" $sha --title "KLAVASUCKER $Version" --notes $Notes; Run "gh release"
Write-Host "Released v$Version"
