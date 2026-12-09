# Builds KLAVASUCKER.exe with the C# compiler that ships with Windows (.NET Framework 4).
param([string]$Extra = "", [string]$Out = "KLAVASUCKER.exe", [switch]$Test)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$src = Get-ChildItem "$root\src\*.cs" | ForEach-Object { $_.FullName }
if ($Extra) { $src += $Extra }
$refs = '-r:System.Windows.Forms.dll', '-r:System.Drawing.dll', '-r:Microsoft.CSharp.dll', '-r:System.Core.dll'
$target = if ($Test) { '-target:exe' } else { '-target:winexe' }
$common = @('-nologo', '-codepage:65001', '-optimize+', '-platform:anycpu') + $refs + @($target)

$ico = "$root\build\klavasucker.ico"
New-Item -ItemType Directory -Force "$root\build" | Out-Null
if (-not $Test -and -not (Test-Path $ico)) {
    # first pass without an icon, then let the program draw its own .ico
    & $csc @common "-out:$root\build\tmp.exe" @src
    if ($LASTEXITCODE) { exit 1 }
    & "$root\build\tmp.exe" --make-icon $ico | Out-Null
    Start-Sleep -Milliseconds 500
    Remove-Item "$root\build\tmp.exe"
}
$iconArg = @()
if (Test-Path $ico) { $iconArg = @("-win32icon:$ico") }
& $csc @common @iconArg "-out:$root\$Out" @src
if ($LASTEXITCODE) { exit 1 }
Write-Host "Built $root\$Out"
