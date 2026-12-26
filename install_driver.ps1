# Rendszergazdai PowerShellben futtasd, a driver leforditasa utan.
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot 'driver\x64\Release'
$inf = Get-ChildItem $root -Recurse -Filter wmffvhid.inf | Where-Object { Test-Path (Join-Path $_.DirectoryName 'wmffvhid.cat') } | Select-Object -First 1
$cer = Get-ChildItem $root -Recurse -Filter *.cer | Select-Object -First 1
$devcon = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\Tools" -Recurse -Filter devcon.exe | Where-Object FullName -match '\\x64\\' | Select-Object -Last 1
if (-not ($inf -and $cer -and $devcon)) { throw "Hianyzik: inf=$inf cer=$cer devcon=$devcon" }
certutil -addstore Root $cer.FullName
certutil -addstore TrustedPublisher $cer.FullName
$exists = Get-PnpDevice -PresentOnly | Where-Object { $_.HardwareID -contains 'root\wmffvhid' }
if ($exists) { & $devcon.FullName update $inf.FullName 'root\wmffvhid' } else { & $devcon.FullName install $inf.FullName 'root\wmffvhid' }

& (Join-Path $PSScriptRoot "ffb_registry.ps1")
