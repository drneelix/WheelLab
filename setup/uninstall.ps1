# WingMan Formula Force eltavolitasa (rendszergazdakent)
$ErrorActionPreference = 'Continue'
Get-Process WheelLab -ErrorAction SilentlyContinue | Stop-Process
Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name WheelLab -ErrorAction SilentlyContinue
Get-PnpDevice | Where-Object { $_.HardwareID -contains 'root\wmffvhid' } |
    ForEach-Object { pnputil /remove-device $_.InstanceId }
Get-WindowsDriver -Online | Where-Object { $_.OriginalFileName -match '\\(wmffvhid|wingman_usb)\.inf$' } |
    ForEach-Object { pnputil /delete-driver $_.Driver /uninstall /force }
foreach ($store in 'Root', 'TrustedPublisher') {
    Get-ChildItem "Cert:\LocalMachine\$store" | Where-Object Subject -like 'CN=WingMan FF helyi alairas*' | Remove-Item
}
$sub = 'System\CurrentControlSet\Control\MediaProperties\PrivateProperties\Joystick\OEM\VID_046D&PID_C291\OEMForceFeedback'
foreach ($hive in 'HKLM', 'HKCU') { Remove-Item -LiteralPath "${hive}:\$sub" -Recurse -Force -ErrorAction SilentlyContinue }
Remove-Item "$env:ProgramFiles\WingMan FF" -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item "$([Environment]::GetFolderPath('CommonPrograms'))\WingMan WheelLab.lnk" -ErrorAction SilentlyContinue
Write-Host 'Eltavolitva. (A korabbi fejlesztoi WDKTestCert tanusitvany, ha van, nem lett torolve.)'
