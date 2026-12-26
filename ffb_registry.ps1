# DirectInput force feedback bejegyzes a 046D:C291 eszkozhoz (rendszergazdakent).
# A meglevo kulcsot elobb az Asztalra menti.
$ErrorActionPreference = 'Stop'
$sub = 'System\CurrentControlSet\Control\MediaProperties\PrivateProperties\Joystick\OEM\VID_046D&PID_C291'
$desk = [Environment]::GetFolderPath('Desktop')
$stamp = Get-Date -Format 'yyyyMMdd_HHmmss'
# id; nev; usage; tipus; parameterek
$effects = @(
 @('20','ConstantForce','26','01,86','fd,03'), @('21','RampForce','27','02,86','fd,03'),
 @('22','Square','30','03,86','fd,03'),        @('23','Sine','31','03,86','fd,03'),
 @('24','Triangle','32','03,86','fd,03'),      @('25','SawtoothUp','33','03,86','fd,03'),
 @('26','SawtoothDown','34','03,86','fd,03'),  @('27','Spring','40','04,c8','65,03'),
 @('28','Damper','41','04,c8','65,03'),        @('29','Inertia','42','04,c8','65,03'),
 @('2A','Friction','43','04,c8','65,03'))
function Bytes($s) { return ,([byte[]]($s.Split(',') | ForEach-Object { [Convert]::ToByte($_, 16) })) }
foreach ($hive in 'HKLM','HKCU') {
    $oem = "${hive}:\$sub"
    if (Test-Path -LiteralPath $oem) {
        reg export "$hive\$sub" "$desk\wingman_oem_${hive}_$stamp.reg" /y | Out-Null
    } else { New-Item -Path $oem -Force | Out-Null }
    $ff = "$oem\OEMForceFeedback"
    if (Test-Path -LiteralPath $ff) { Remove-Item -LiteralPath $ff -Recurse -Force }
    New-Item -Path "$ff\Effects" -Force | Out-Null
    New-ItemProperty -LiteralPath $ff -Name CLSID -Value '{EEC6993A-B3FD-11D2-A916-00C04FB98638}' | Out-Null
    New-ItemProperty -LiteralPath $ff -Name CreatedBy -PropertyType Binary -Value (Bytes '00,08,00,00') | Out-Null
    New-ItemProperty -LiteralPath $ff -Name Attributes -PropertyType Binary -Value (Bytes '00,00,00,00,40,42,0f,00,40,42,0f,00') | Out-Null
    foreach ($e in $effects) {
        $k = "$ff\Effects\{13541C$($e[0])-8E33-11D0-9AD0-00A0C9A06E35}"
        New-Item -Path $k -Force | Out-Null
        Set-ItemProperty -LiteralPath $k -Name '(default)' -Value "GUID_$($e[1])"
        $attr = "$($e[2]),00,0f,00,$($e[3]),00,00,$($e[4]),00,00,$($e[4]),00,00,20,00,00,00"
        New-ItemProperty -LiteralPath $k -Name Attributes -PropertyType Binary -Value (Bytes $attr) | Out-Null
    }
    Write-Host "Force feedback bejegyzes kesz: $hive"
}
