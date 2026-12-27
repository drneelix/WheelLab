# Elozetes feltetel: build_driver.bat mar lefutott. Eredmeny: release\ mappa es WingManFF-setup.zip
$ErrorActionPreference = 'Stop'
$rel = Join-Path $PSScriptRoot 'release'
if (Test-Path $rel) { Remove-Item $rel -Recurse -Force }
New-Item -ItemType Directory "$rel\driver", "$rel\usb" | Out-Null

$inf = Get-ChildItem "$PSScriptRoot\driver\x64\Release" -Recurse -Filter wmffvhid.inf |
    Where-Object { Test-Path (Join-Path $_.DirectoryName 'wmffvhid.cat') } | Select-Object -First 1
if (-not $inf) { throw 'Nincs leforditott driver. Futtasd elobb a build_driver.bat fajlt.' }
foreach ($f in 'wmffvhid.inf', 'wmffvhid.cat', 'wmffvhid.dll') { Copy-Item (Join-Path $inf.DirectoryName $f) "$rel\driver" }

Copy-Item "$PSScriptRoot\driver\wingman_usb.inf" "$rel\usb"
# WDK NuGet csomag (GitHub Actions) vagy telepitett WDK
$inf2cat = Get-ChildItem "$PSScriptRoot\packages", "${env:ProgramFiles(x86)}\Windows Kits\10\bin" -Recurse -Filter Inf2Cat.exe -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $inf2cat) { throw 'Inf2Cat.exe nem talalhato (WDK).' }
& $inf2cat.FullName "/driver:$rel\usb" /os:10_X64
if ($LASTEXITCODE) { throw 'Inf2Cat hiba' }

$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$res = @("/resource:$PSScriptRoot\assets\wheellab.ico,wheellab.ico", "/resource:$PSScriptRoot\assets\wheellab-off.ico,wheellab-off.ico")
$res += Get-ChildItem "$PSScriptRoot\lang\*.lang" | ForEach-Object { "/resource:$($_.FullName),lang.$($_.Name)" }
& $csc /nologo /codepage:65001 /target:winexe /platform:x64 "/out:$rel\WheelLab.exe" "/win32icon:$PSScriptRoot\assets\wheellab.ico" "/win32manifest:$PSScriptRoot\assets\app.manifest" $res /r:System.Windows.Forms.dll /r:System.Drawing.dll "$PSScriptRoot\src\*.cs"
if ($LASTEXITCODE) { throw 'WheelLab forditasi hiba' }

Copy-Item "$PSScriptRoot\setup\*", "$PSScriptRoot\ffb_registry.ps1" $rel
Copy-Item "$PSScriptRoot\LICENSE", "$PSScriptRoot\THIRD_PARTY.md", "$PSScriptRoot\README.md", "$PSScriptRoot\README.en.md" $rel
Copy-Item "$PSScriptRoot\LICENSES" $rel -Recurse
Compress-Archive "$rel\*" "$PSScriptRoot\WingManFF-setup.zip" -Force
Write-Host "Kesz: $PSScriptRoot\WingManFF-setup.zip"
