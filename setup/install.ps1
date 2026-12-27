# WingMan Formula Force telepito (Windows 10/11 x64, rendszergazdakent)
$ErrorActionPreference = 'Stop'
if (-not [Environment]::Is64BitProcess) { throw '64 bites Windows es PowerShell kell.' }
Start-Transcript "$([Environment]::GetFolderPath('Desktop'))\wingman_install.txt" -Force | Out-Null

Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
public static class WmSetup
{
    [StructLayout(LayoutKind.Sequential)] struct DevInfo { public int cbSize; public Guid Class; public int DevInst; public IntPtr Reserved; }
    [DllImport("setupapi.dll", SetLastError = true)] static extern IntPtr SetupDiCreateDeviceInfoList(ref Guid cls, IntPtr hwnd);
    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool SetupDiCreateDeviceInfo(IntPtr set, string name, ref Guid cls, string desc, IntPtr hwnd, int flags, ref DevInfo d);
    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool SetupDiSetDeviceRegistryProperty(IntPtr set, ref DevInfo d, int prop, byte[] buf, int size);
    [DllImport("setupapi.dll", SetLastError = true)] static extern bool SetupDiCallClassInstaller(int func, IntPtr set, ref DevInfo d);
    [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
    [DllImport("newdev.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool UpdateDriverForPlugAndPlayDevices(IntPtr hwnd, string hwid, string inf, int flags, out bool reboot);

    public static void CreateRootDevice(string hwid)
    {
        Guid cls = new Guid("745a17a0-74d3-11d0-b6fe-00a0c90f57da");   // HIDClass
        IntPtr set = SetupDiCreateDeviceInfoList(ref cls, IntPtr.Zero);
        if (set == new IntPtr(-1)) throw new Win32Exception();
        try
        {
            DevInfo d = new DevInfo(); d.cbSize = Marshal.SizeOf(typeof(DevInfo));
            if (!SetupDiCreateDeviceInfo(set, "HIDClass", ref cls, null, IntPtr.Zero, 1, ref d)) throw new Win32Exception();
            byte[] id = Encoding.Unicode.GetBytes(hwid + "\0\0");
            if (!SetupDiSetDeviceRegistryProperty(set, ref d, 1, id, id.Length)) throw new Win32Exception();
            if (!SetupDiCallClassInstaller(0x19, set, ref d)) throw new Win32Exception();
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
    }

    // true: ujrainditas szukseges
    public static bool Update(string hwid, string inf)
    {
        bool reboot;
        if (!UpdateDriverForPlugAndPlayDevices(IntPtr.Zero, hwid, inf, 1, out reboot)) throw new Win32Exception();
        return reboot;
    }
}
'@

function Present($hwid) {
    [bool](Get-PnpDevice -PresentOnly | Where-Object { $_.HardwareID -contains $hwid -or $_.InstanceId -like "$hwid\*" })
}

$work = Join-Path $env:TEMP 'wingman_setup'
if (Test-Path $work) { Remove-Item $work -Recurse -Force }
New-Item -ItemType Directory $work | Out-Null
Copy-Item "$PSScriptRoot\driver", "$PSScriptRoot\usb" $work -Recurse

# 1. Gepenkent uj alairo tanusitvany; a privat kulcsot az alairas utan toroljuk
Write-Host '1/5 Driver alairasa...'
$cert = New-SelfSignedCertificate -Type CodeSigningCert -Subject "CN=WingMan FF helyi alairas ($env:COMPUTERNAME)" `
    -CertStoreLocation Cert:\LocalMachine\My -KeyExportPolicy NonExportable -NotAfter (Get-Date).AddYears(10)
try {
    Export-Certificate -Cert $cert -FilePath "$work\wingman.cer" | Out-Null
    Import-Certificate -FilePath "$work\wingman.cer" -CertStoreLocation Cert:\LocalMachine\Root | Out-Null
    Import-Certificate -FilePath "$work\wingman.cer" -CertStoreLocation Cert:\LocalMachine\TrustedPublisher | Out-Null
    foreach ($f in "$work\driver\wmffvhid.dll", "$work\driver\wmffvhid.cat", "$work\usb\wingman_usb.cat") {
        $sig = Set-AuthenticodeSignature -FilePath $f -Certificate $cert -HashAlgorithm SHA256
        if ($sig.Status -ne 'Valid') { throw "Alairas sikertelen: $f ($($sig.StatusMessage))" }
    }
} finally {
    Remove-Item "Cert:\LocalMachine\My\$($cert.Thumbprint)" -DeleteKey
}

$reboot = $false
Write-Host '2/5 Kormany USB driver (WinUSB)...'
pnputil /add-driver "$work\usb\wingman_usb.inf" /install
if (Present 'USB\VID_046D&PID_C291') {
    if ([WmSetup]::Update('USB\VID_046D&PID_C291', "$work\usb\wingman_usb.inf")) { $reboot = $true }
} else { Write-Host 'A kormany nincs csatlakoztatva; csatlakoztataskor telepul.' }

Write-Host '3/5 Virtualis vezerlo...'
if (-not (Present 'root\wmffvhid')) { [WmSetup]::CreateRootDevice('root\wmffvhid') }
if ([WmSetup]::Update('root\wmffvhid', "$work\driver\wmffvhid.inf")) { $reboot = $true }

Write-Host '4/5 Force feedback bejegyzesek...'
& "$PSScriptRoot\ffb_registry.ps1"

Write-Host '5/5 WheelLab program...'
Get-Process WheelLab -ErrorAction SilentlyContinue | Stop-Process -PassThru | Wait-Process -Timeout 10
$dst = "$env:ProgramFiles\WingMan FF"
New-Item -ItemType Directory $dst -Force | Out-Null
Copy-Item "$PSScriptRoot\WheelLab.exe" $dst -Force
Unblock-File "$dst\WheelLab.exe"
$lnk = (New-Object -ComObject WScript.Shell).CreateShortcut("$([Environment]::GetFolderPath('CommonPrograms'))\WingMan WheelLab.lnk")
$lnk.TargetPath = "$dst\WheelLab.exe"
$lnk.Save()

Remove-Item $work -Recurse -Force
Write-Host 'Telepites kesz.'
if ($reboot) { Write-Host 'Inditsd ujra a gepet.' }
Stop-Transcript | Out-Null
