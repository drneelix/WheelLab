// WheelLab - Logitech WingMan Formula Force (046D:C291) tesztprogram, WinUSB + I-Force protokoll
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

static class Native
{
    [StructLayout(LayoutKind.Sequential)]
    public struct IfData { public int cbSize; public Guid Class; public int Flags; public IntPtr Reserved; }
    [StructLayout(LayoutKind.Sequential)]
    public struct PipeInfo { public int Type; public byte Id; public ushort MaxPacket; public byte Interval; }

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr e, IntPtr w, int flags);
    [DllImport("setupapi.dll", SetLastError = true)]
    public static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr dev, ref Guid g, int i, ref IfData d);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref IfData d, IntPtr detail, int size, out int req, IntPtr info);
    [DllImport("setupapi.dll")]
    public static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl);
    [DllImport("winusb.dll", SetLastError = true)]
    public static extern bool WinUsb_Initialize(SafeFileHandle f, out IntPtr h);
    [DllImport("winusb.dll", SetLastError = true)]
    public static extern bool WinUsb_Free(IntPtr h);
    [DllImport("winusb.dll", SetLastError = true)]
    public static extern bool WinUsb_QueryPipe(IntPtr h, byte alt, byte index, out PipeInfo info);
    [DllImport("winusb.dll", SetLastError = true)]
    public static extern bool WinUsb_SetPipePolicy(IntPtr h, byte pipe, int policy, int len, ref int value);
    [DllImport("winusb.dll", SetLastError = true)]
    public static extern bool WinUsb_ReadPipe(IntPtr h, byte pipe, byte[] buf, int len, out int done, IntPtr ov);
    [DllImport("winusb.dll", SetLastError = true)]
    public static extern bool WinUsb_WritePipe(IntPtr h, byte pipe, byte[] buf, int len, out int done, IntPtr ov);
}

sealed class Wheel : IDisposable
{
    SafeFileHandle file; IntPtr usb; byte pipeIn, pipeOut; int inSize;
    Thread reader; volatile bool running;
    public event Action<byte[]> Packet;
    public event Action<string> Error;
    public event Action<byte[]> Sent;
    public volatile bool Lost;
    public string Path;

    static IEnumerable<string> Paths()
    {
        var guids = new List<Guid>();
        using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\USB\VID_046D&PID_C291"))
            if (k != null)
                foreach (var inst in k.GetSubKeyNames())
                    using (var p = k.OpenSubKey(inst + @"\Device Parameters"))
                    {
                        if (p == null) continue;
                        object v = p.GetValue("DeviceInterfaceGUIDs") ?? p.GetValue("DeviceInterfaceGUID");
                        var list = v as string[] ?? (v is string ? new[] { (string)v } : new string[0]);
                        foreach (var s in list) { Guid g; if (Guid.TryParse(s, out g)) guids.Add(g); }
                    }
        guids.Add(new Guid("A5DCBF10-6530-11D2-901F-00C04FB951ED")); // altalanos USB eszkoz interfesz

        foreach (var guid in guids)
        {
            Guid g = guid;
            IntPtr set = Native.SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, 0x12);
            if (set == new IntPtr(-1)) continue;
            try
            {
                var d = new Native.IfData(); d.cbSize = Marshal.SizeOf(typeof(Native.IfData));
                for (int i = 0; Native.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d); i++)
                {
                    int req;
                    Native.SetupDiGetDeviceInterfaceDetail(set, ref d, IntPtr.Zero, 0, out req, IntPtr.Zero);
                    IntPtr mem = Marshal.AllocHGlobal(req);
                    string path = null;
                    Marshal.WriteInt32(mem, IntPtr.Size == 8 ? 8 : 6);
                    if (Native.SetupDiGetDeviceInterfaceDetail(set, ref d, mem, req, out req, IntPtr.Zero))
                        path = Marshal.PtrToStringUni(new IntPtr(mem.ToInt64() + 4));
                    Marshal.FreeHGlobal(mem);
                    if (path != null && path.ToLowerInvariant().Contains("vid_046d&pid_c291")) yield return path;
                }
            }
            finally { Native.SetupDiDestroyDeviceInfoList(set); }
        }
    }

    public static Wheel Open()
    {
        string last = "A kormany (046D:C291) nem talalhato.";
        foreach (var path in Paths())
        {
            var w = new Wheel(); w.Path = path;
            w.file = Native.CreateFile(path, 0xC0000000, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero);
            if (w.file.IsInvalid) { last = "CreateFile: " + new Win32Exception().Message; continue; }
            if (!Native.WinUsb_Initialize(w.file, out w.usb)) { last = "WinUsb_Initialize: " + new Win32Exception().Message; w.file.Dispose(); continue; }
            Native.PipeInfo p;
            for (byte i = 0; Native.WinUsb_QueryPipe(w.usb, 0, i, out p); i++)
            {
                if (p.Type != 3) continue; // interrupt
                if ((p.Id & 0x80) != 0) { w.pipeIn = p.Id; w.inSize = p.MaxPacket; } else w.pipeOut = p.Id;
            }
            if (w.pipeIn == 0 || w.pipeOut == 0) { last = "Hianyzik az interrupt vegpont."; w.Dispose(); continue; }
            int timeout = 500;
            Native.WinUsb_SetPipePolicy(w.usb, w.pipeOut, 3, 4, ref timeout);
            return w;
        }
        throw new IOException(last);
    }

    public void Start()
    {
        running = true;
        reader = new Thread(ReadLoop); reader.IsBackground = true; reader.Start();
    }

    void ReadLoop()
    {
        var buf = new byte[Math.Max(inSize, 16)];
        int timeout = 200;
        Native.WinUsb_SetPipePolicy(usb, pipeIn, 3, 4, ref timeout);
        while (running)
        {
            int n;
            if (Native.WinUsb_ReadPipe(usb, pipeIn, buf, buf.Length, out n, IntPtr.Zero))
            {
                if (n > 0 && Packet != null) { var c = new byte[n]; Array.Copy(buf, c, n); Packet(c); }
            }
            else
            {
                int e = Marshal.GetLastWin32Error();
                if (e == 121) continue; // idotullepes: nincs valtozas
                if (running && Error != null) Error("Olvasasi hiba: " + new Win32Exception(e).Message);
                if (running) Lost = true;
                break;
            }
        }
    }

    public void Send(params byte[] data)
    {
        int n;
        if (Sent != null) Sent(data);
        lock (this)
            if (!Native.WinUsb_WritePipe(usb, pipeOut, data, data.Length, out n, IntPtr.Zero) && Error != null)
                Error("Irasi hiba: " + new Win32Exception().Message);
        Thread.Sleep(5);
    }
    public void SendNow(params byte[] data)
    {
        int n;
        if (Sent != null) Sent(data);
        lock (this)
            if (!Native.WinUsb_WritePipe(usb, pipeOut, data, data.Length, out n, IntPtr.Zero) && Error != null)
                Error("Irasi hiba: " + new Win32Exception().Message);
    }
    public void Level(int level) { SendNow(0x03, 0x00, 0x00, (byte)(sbyte)level); }
    // 0xFFFF ms: a leghosszabb idotartam; a motor 30 masodpercenkent ujrainditja
    public void StartConstant() { Effect(0, 0x00, 0x20, 0xFFFF, 0x0000, 0xFFFF); }
    public void Replay(byte ch) { SendNow(0x41, ch, 0x01, 0x01); }
    public void Stop(byte ch) { Send(0x41, ch, 0x00, 0x00); }
    // ch 2 = rugo (0x40), ch 3 = csillapitas (0x41)
    public void Condition(byte ch, int kp, int kn, int center, int dead, int sp, int sn)
    {
        SendNow(0x05, (byte)(ch * 0x10), 0x00, (byte)(sbyte)kp, (byte)(sbyte)kn, Lo(center), Hi(center), Lo(dead), Hi(dead), (byte)sp, (byte)sn);
    }
    public void StartCondition(byte ch) { Effect(ch, (byte)(ch == 2 ? 0x40 : 0x41), 0x40, 0xFFFF, ch * 0x10, 0xFFFF); }

    // --- I-Force parancsok ---
    static byte Lo(int v) { return (byte)(v & 0xFF); }
    static byte Hi(int v) { return (byte)((v >> 8) & 0xFF); }
    public void StopAll() { Send(0x42, 0x01); Send(0x42, 0x04); }
    public void Gain(int percent) { Send(0x43, (byte)(percent * 0x80 / 100)); }
    public void AutoCenter(bool on, int percent)
    {
        Send(0x40, 0x03, (byte)percent);
        Send(0x40, 0x04, (byte)(on ? 1 : 0));
    }
    void Effect(byte ch, byte wave, byte axes, int ms, int addr1, int addr2)
    {
        Send(0x01, ch, wave, axes, Lo(ms), Hi(ms), 0x5A, 0, 0, Lo(addr1), Hi(addr1), Lo(addr2), Hi(addr2), 0, 0);
        Send(0x41, ch, 0x01, 0x01);
    }
    public void Constant(int level, int ms)
    {
        Send(0x03, 0x00, 0x00, (byte)(sbyte)level);
        Effect(0, 0x00, 0x20, ms, 0x0000, 0xFFFF);
    }
    public void Sine(int magnitude, int periodMs, int ms)
    {
        Send(0x04, 0x10, 0x00, (byte)magnitude, 0, 0, Lo(periodMs), Hi(periodMs));
        Effect(1, 0x22, 0x20, ms, 0x0010, 0xFFFF);
    }
    public void Spring(int k, int ms)
    {
        Send(0x05, 0x20, 0x00, (byte)k, (byte)k, 0, 0, 0, 0, 100, 100);
        Effect(2, 0x40, 0x40, ms, 0x0020, 0xFFFF);
    }

    public void Dispose()
    {
        running = false;
        if (reader != null) reader.Join(1000);
        if (usb != IntPtr.Zero) { Native.WinUsb_Free(usb); usb = IntPtr.Zero; }
        if (file != null) file.Dispose();
    }
}

// Kapcsolat a virtualis HID eszkoz gyartoi csatornajaval (Col02)
sealed class Feeder
{
    [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
    [DllImport("hid.dll", SetLastError = true)] static extern bool HidD_GetAttributes(SafeFileHandle h, ref Attr a);
    [DllImport("hid.dll", SetLastError = true)] static extern bool HidD_SetFeature(SafeFileHandle h, byte[] buf, int len);
    [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr data);
    [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr data);
    [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr data, byte[] caps);
    [DllImport("hid.dll")] static extern bool HidD_SetNumInputBuffers(SafeFileHandle h, int n);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool ReadFile(SafeFileHandle h, byte[] buf, int len, out int done, IntPtr ov);
    [StructLayout(LayoutKind.Sequential)] struct Attr { public int Size; public ushort Vid, Pid, Ver; }
    SafeFileHandle dev, readDev;   // kulon iro es olvaso kezelo

    // kalibracio a naplokbol
    const int XMin = -1976, XMax = 2044, GasDown = 67;

    static bool IsVendor(SafeFileHandle h)
    {
        IntPtr pd;
        if (!HidD_GetPreparsedData(h, out pd)) return false;
        var caps = new byte[64];
        HidP_GetCaps(pd, caps);
        HidD_FreePreparsedData(pd);
        return BitConverter.ToUInt16(caps, 2) == 0xFF00; // UsagePage
    }

    public static Feeder Open()
    {
        Guid g; HidD_GetHidGuid(out g);
        IntPtr set = Native.SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, 0x12);
        if (set == new IntPtr(-1)) return null;
        try
        {
            var d = new Native.IfData(); d.cbSize = Marshal.SizeOf(typeof(Native.IfData));
            for (int i = 0; Native.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d); i++)
            {
                int req;
                Native.SetupDiGetDeviceInterfaceDetail(set, ref d, IntPtr.Zero, 0, out req, IntPtr.Zero);
                IntPtr mem = Marshal.AllocHGlobal(req);
                string path = null;
                Marshal.WriteInt32(mem, IntPtr.Size == 8 ? 8 : 6);
                if (Native.SetupDiGetDeviceInterfaceDetail(set, ref d, mem, req, out req, IntPtr.Zero))
                    path = Marshal.PtrToStringUni(new IntPtr(mem.ToInt64() + 4));
                Marshal.FreeHGlobal(mem);
                if (path == null) continue;
                var h = Native.CreateFile(path, 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                var a = new Attr(); a.Size = 12;
                if (!h.IsInvalid && HidD_GetAttributes(h, ref a) && a.Vid == 0x046D && a.Pid == 0xC291 && IsVendor(h))
                {
                    var f = new Feeder(); f.dev = h;
                    f.readDev = Native.CreateFile(path, 0x80000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                    return f;
                }
                h.Dispose();
            }
        }
        finally { Native.SetupDiDestroyDeviceInfoList(set); }
        return null;
    }

    public volatile bool Lost;
    public void Dispose() { dev.Dispose(); readDev.Dispose(); }

    public void StartReading(Action<byte[]> packet)
    {
        if (readDev.IsInvalid) return;
        HidD_SetNumInputBuffers(readDev, 512);
        var t = new Thread(() =>
        {
            var buf = new byte[20];
            int n;
            while (ReadFile(readDev, buf, buf.Length, out n, IntPtr.Zero))
            {
                if (n < 2 || buf[0] != 0x21) continue;
                var p = new byte[Math.Min((int)buf[1], 18)];
                Array.Copy(buf, 2, p, 0, p.Length);
                if (p.Length > 0) packet(p);
            }
            Lost = true;
        });
        t.IsBackground = true; t.Start();
    }

    static int Clamp(int v, int max) { return v < 0 ? 0 : v > max ? max : v; }

    // Map[fizikai bit] = virtualis gomb sorszama (0..5)
    public volatile int[] Map = { 5, 4, 2, 3, 1, 0 };

    int Buttons(int bits)
    {
        var m = Map; int r = 0;
        for (int i = 0; i < 6; i++) if ((bits & (1 << i)) != 0) r |= 1 << m[i];
        return r;
    }

    public void Push(byte[] p)
    {
        if (p.Length < 7 || p[0] != 0x03) return;
        int raw = (short)(p[1] | (p[2] << 8));
        int x = Clamp((raw - XMin) * 4095 / (XMax - XMin), 4095);
        int gas = Clamp((p[3] - GasDown) * 255 / (255 - GasDown), 255);
        HidD_SetFeature(dev, new byte[] { 0x20, (byte)x, (byte)(x >> 8), p[4], (byte)gas, (byte)Buttons(p[6]), 0 }, 7);
    }
}

// HID PID csomagok -> I-Force parancsok.
// Az allando, rampa es periodikus effekteket a program keveri egyetlen erove;
// a rugo es a csillapitas a kormany sajat effektje.
sealed class FfbEngine
{
    class Fx
    {
        public int Type, Duration, Gain = 255, DirEnable, Dir;
        public int Magnitude, Offset, Phase, Period, RampStart, RampEnd;
        public int Attack, Fade, AttackTime, FadeTime;
        public int Cp, Kp, Kn, Sp = 10000, Sn = 10000, Dead;
        public bool Playing; public int Loops = 1; public long Start;
    }
    readonly Fx[] fx = new Fx[256];
    readonly Stopwatch clock = Stopwatch.StartNew();
    int deviceGain = 255; bool enabled = true, paused;
    bool constOn; int lastLevel;
    long replayed;
    readonly bool[] condOn = new bool[4]; readonly string[] condLast = new string[4];
    public volatile bool Invert;
    // effektcsoportok erossege szazalekban
    public volatile int ConstantPct = 100, PeriodicPct = 100, SpringPct = 100, DamperPct = 100;
    public volatile int Packets, Active, Output;

    public FfbEngine() { for (int i = 0; i < fx.Length; i++) fx[i] = new Fx(); }

    static int S16(byte[] p, int i) { return i + 1 < p.Length ? (short)(p[i] | (p[i + 1] << 8)) : 0; }
    static int U16(byte[] p, int i) { return S16(p, i) & 0xFFFF; }

    public void Packet(byte[] p)
    {
        if (p.Length < 2) return;
        lock (fx)
        {
            Packets++;
            var e = fx[p[1]];
            switch (p[0])
            {
                case 0x01: if (p.Length >= 13) { e.Type = p[2]; e.Duration = U16(p, 3); e.Gain = p[9]; e.DirEnable = p[11] & 2; e.Dir = p[12]; } break;
                case 0x02: if (p.Length >= 14) { e.Attack = U16(p, 2); e.Fade = U16(p, 4); e.AttackTime = U16(p, 6); e.FadeTime = U16(p, 10); } break;
                case 0x03: if (p.Length >= 15 && (p[2] & 0x0F) == 0) { e.Cp = S16(p, 3); e.Kp = S16(p, 5); e.Kn = S16(p, 7); e.Sp = U16(p, 9); e.Sn = U16(p, 11); e.Dead = U16(p, 13); } break;
                case 0x04: if (p.Length >= 12) { e.Magnitude = U16(p, 2); e.Offset = S16(p, 4); e.Phase = U16(p, 6); e.Period = U16(p, 8); } break;
                case 0x05:
                    if (p.Length == 3) fx[p[2]] = new Fx { Type = p[1] };       // uj effekt (driver)
                    else e.Magnitude = S16(p, 2);                               // allando ero
                    break;
                case 0x06: if (p.Length >= 6) { e.RampStart = S16(p, 2); e.RampEnd = S16(p, 4); } break;
                case 0x0A:
                    if (p.Length < 4) break;
                    if (p[2] == 3) { e.Playing = false; break; }
                    if (p[2] == 2) foreach (var o in fx) o.Playing = false;
                    e.Playing = true; e.Loops = p[3]; e.Start = clock.ElapsedMilliseconds;
                    break;
                case 0x0B:
                    if (p[1] == 0xFF) Clear(); else fx[p[1]] = new Fx();
                    break;
                case 0x0C:
                    if (p[1] == 1) enabled = true;
                    else if (p[1] == 2) enabled = false;
                    else if (p[1] == 3) foreach (var o in fx) o.Playing = false;
                    else if (p[1] == 4) { Clear(); enabled = true; paused = false; }
                    else if (p[1] == 5) paused = true;
                    else if (p[1] == 6) paused = false;
                    break;
                case 0x0D: deviceGain = p[1]; break;
            }
        }
    }

    void Clear() { for (int i = 0; i < fx.Length; i++) fx[i] = new Fx(); deviceGain = 255; }
    public void Reset() { lock (fx) { Clear(); enabled = true; paused = false; } }
    // MINDEN ERO LE utan a hardver ujraindithato legyen
    public void Forget() { lock (fx) { constOn = false; lastLevel = 0; for (int i = 0; i < 4; i++) { condOn[i] = false; condLast[i] = null; } } }

    static double Envelope(Fx e, double level, double t, double total)
    {
        double a = Math.Abs(level), v = a;
        if (e.AttackTime > 0 && t < e.AttackTime) v = e.Attack + (a - e.Attack) * t / e.AttackTime;
        else if (e.FadeTime > 0 && total > 0 && t > total - e.FadeTime) v = e.Fade + (a - e.Fade) * Math.Max(0, total - t) / e.FadeTime;
        return level < 0 ? -v : v;
    }

    public void Tick(Wheel w)
    {
        double force = 0; int active = 0; bool mixed = false;
        var k = new double[4, 2]; var sat = new int[4, 2]; var center = new int[4]; var dead = new int[4]; var has = new bool[4];
        lock (fx)
        {
            long now = clock.ElapsedMilliseconds;
            foreach (var e in fx)
            {
                if (!e.Playing) continue;
                bool infinite = e.Duration == 0 || e.Duration >= 0x7FFF;
                double total = infinite || e.Loops == 255 ? 0 : (double)e.Duration * Math.Max(1, e.Loops);
                double t = now - e.Start;
                if (total > 0 && t >= total) { e.Playing = false; continue; }
                active++;
                double gain = e.Gain / 255.0 * deviceGain / 255.0;
                if (e.Type >= 8 && e.Type <= 11)
                {
                    int ch = e.Type == 8 ? 2 : 3;
                    double scale = gain * (e.Type >= 10 ? 0.5 : 1.0) * (ch == 2 ? SpringPct : DamperPct) / 100.0;
                    k[ch, 0] += e.Kp * scale; k[ch, 1] += e.Kn * scale;
                    sat[ch, 0] = Math.Max(sat[ch, 0], e.Sp == 0 ? 10000 : e.Sp);
                    sat[ch, 1] = Math.Max(sat[ch, 1], e.Sn == 0 ? 10000 : e.Sn);
                    if (!has[ch]) { center[ch] = e.Cp; dead[ch] = e.Dead; has[ch] = true; }
                    continue;
                }
                mixed = true;
                double local = infinite ? t : t % e.Duration;
                double v = 0;
                if (e.Type == 1) v = Envelope(e, e.Magnitude, t, total);
                else if (e.Type == 2)
                    v = Envelope(e, e.RampStart + (e.RampEnd - e.RampStart) * (infinite ? 0 : local / e.Duration), t, total);
                else if (e.Type >= 3 && e.Type <= 7)
                {
                    double ph = local / Math.Max(1, e.Period) + e.Phase / 36000.0;
                    ph -= Math.Floor(ph);
                    double wave = e.Type == 3 ? (ph < 0.5 ? 1 : -1)
                                : e.Type == 4 ? Math.Sin(ph * 2 * Math.PI)
                                : e.Type == 5 ? 1 - 4 * Math.Abs(ph - 0.5)
                                : e.Type == 6 ? 2 * ph - 1
                                : 1 - 2 * ph;
                    v = e.Offset + Envelope(e, e.Magnitude, t, total) * wave;
                }
                double dir = 1;
                if (e.DirEnable != 0)
                {
                    double s = Math.Sin(e.Dir * 2 * Math.PI / 255.0);
                    if (Math.Abs(s) > 0.05) dir = s;    // egy tengelynel a 0/180 fokot elore iranynak vesszuk
                }
                force += v * gain * dir * (e.Type <= 2 ? ConstantPct : PeriodicPct) / 100.0;
            }
            if (!enabled || paused) { force = 0; has[2] = has[3] = false; mixed = false; }
        }
        Active = active;

        int level = (int)Math.Round(Math.Max(-10000, Math.Min(10000, force)) * 127 / 10000);
        if (Invert) level = -level;
        Output = level;
        if (mixed)
        {
            if (!constOn) { w.Level(level); w.StartConstant(); constOn = true; lastLevel = level; }
            else if (level != lastLevel) { w.Level(level); lastLevel = level; }
        }
        else if (constOn) { w.Level(0); w.Stop(0); constOn = false; lastLevel = 0; }

        Refresh(w);
        for (int ch = 2; ch <= 3; ch++)
        {
            if (!has[ch]) { if (condOn[ch]) { w.Stop((byte)ch); condOn[ch] = false; condLast[ch] = null; } continue; }
            int kp = Limit(k[ch, 0] / 100, -100, 100), kn = Limit(k[ch, 1] / 100, -100, 100);
            int c = Limit(center[ch] / 20.0, -500, 500), db = Limit(dead[ch] / 10.0, 0, 1000);
            int sp = Limit(sat[ch, 0] / 100.0, 0, 100), sn = Limit(sat[ch, 1] / 100.0, 0, 100);
            string key = kp + " " + kn + " " + c + " " + db + " " + sp + " " + sn;
            if (key != condLast[ch]) { w.Condition((byte)ch, kp, kn, c, db, sp, sn); condLast[ch] = key; }
            if (!condOn[ch]) { w.StartCondition((byte)ch); condOn[ch] = true; }
        }
    }

    void Refresh(Wheel w)
    {
        long now = clock.ElapsedMilliseconds;
        if (now - replayed < 30000) return;
        replayed = now;
        if (constOn) w.Replay(0);
        for (int ch = 2; ch <= 3; ch++) if (condOn[ch]) w.Replay((byte)ch);
    }

    static int Limit(double v, int min, int max) { return (int)Math.Round(Math.Max(min, Math.Min(max, v))); }

    // Jatek nelkuli proba: ugyanazokat a csomagokat adja, mint egy jatek
    public void SelfTest()
    {
        var t = new Thread(() =>
        {
            Action<byte, byte, int> setup = (id, type, dur) =>
            {
                Packet(new byte[] { 5, type, id });
                Packet(new byte[] { 1, id, type, (byte)dur, (byte)(dur >> 8), 0, 0, 0, 0, 255, 0, 1, 0, 0 });
            };
            Action<byte> play = id => Packet(new byte[] { 0x0A, id, 1, 1 });
            setup(40, 1, 1000);
            Packet(new byte[] { 5, 40, 0xA0, 0x0F }); play(40); Thread.Sleep(1500);   // +4000
            Packet(new byte[] { 5, 40, 0x60, 0xF0 }); play(40); Thread.Sleep(1500);   // -4000
            setup(39, 4, 1500);
            Packet(new byte[] { 4, 39, 0xA0, 0x0F, 0, 0, 0, 0, 80, 0, 0, 0 }); play(39); Thread.Sleep(2000);
            setup(38, 8, 4000);   // rugo: kp = kn = 6000
            Packet(new byte[] { 3, 38, 0, 0, 0, 0x70, 0x17, 0x70, 0x17, 0x10, 0x27, 0x10, 0x27, 0, 0 }); play(38);
        });
        t.IsBackground = true; t.Start();
    }
}

sealed class MainForm : Form
{
    Wheel wheel;
    Feeder feeder;
    readonly FfbEngine engine = new FfbEngine();
    volatile bool mixing;
    Thread mixer;
    Label ffb = new Label();
    CheckBox invert = new CheckBox();
    [DllImport("winmm.dll")] static extern int timeBeginPeriod(int ms);
    byte[] state, status;
    int minX = 0, maxX = 0;
    readonly StringBuilder log = new StringBuilder();
    Label axes = new Label(), buttons = new Label(), raw = new Label();
    ProgressBar barX = new ProgressBar(), barGas = new ProgressBar(), barBrake = new ProgressBar();
    TrackBar gain = new TrackBar(), strength = new TrackBar();
    CheckBox center = new CheckBox(), autostart = new CheckBox(), toTray = new CheckBox();
    TrackBar sConstant = new TrackBar(), sPeriodic = new TrackBar(), sSpring = new TrackBar(), sDamper = new TrackBar();
    readonly NotifyIcon tray = new NotifyIcon();
    readonly System.Windows.Forms.Timer saveTimer = new System.Windows.Forms.Timer(), linkTimer = new System.Windows.Forms.Timer();
    bool hidden, started, loaded, quitting, cleaned;
    PowerModeChangedEventHandler power;
    string wheelError, feederError;
    TextBox messages = new TextBox();

    static readonly string[] Names = { "JA", "BA", "BF", "JF", "JFU", "BFU" };
    static readonly string[] Where = { "jobb alsó", "bal alsó", "bal felső", "jobb felső", "kormány alatti jobb", "kormány alatti bal" };
    static readonly string[] Actions = { "elfogadás", "újra útra (respawn)", "nézetváltás", "kézifék", "váltás fel", "váltás le" };
    int[] map = { 5, 4, 2, 3, 1, 0 };   // megmert kiosztas
    bool mapped = true;
    int wizard = -1, held;
    int[] newMap;
    static readonly string SettingsFile = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WheelLab", "settings.ini");

    public MainForm(bool startHidden)
    {
        hidden = startHidden;
        Text = "WheelLab 0.6 - WingMan Formula Force";
        ClientSize = new Size(580, 640); Font = new Font("Segoe UI", 9);
        FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false;

        var tabs = new TabControl(); Add(this, tabs, 0, 0, 580, 400);
        var pWheel = Page(tabs, "Kormány"); var pForce = Page(tabs, "Erők"); var pApp = Page(tabs, "Program");

        // --- Kormany lap
        int y = 10;
        Add(pWheel, axes, 10, y, 540, 20); y += 24;
        Row(pWheel, "Kormány", barX, ref y, 4095); Row(pWheel, "Gáz", barGas, ref y, 255); Row(pWheel, "Fék", barBrake, ref y, 255);
        Add(pWheel, buttons, 10, y, 540, 20); y += 22;
        Add(pWheel, raw, 10, y, 540, 20); y += 24;
        Add(pWheel, ffb, 10, y, 540, 20); y += 30;
        Button(pWheel, "Erő balra/jobbra A (2 mp)", 10, y, delegate { Do(w => w.Constant(40, 2000)); });
        Button(pWheel, "Erő balra/jobbra B (2 mp)", 190, y, delegate { Do(w => w.Constant(-40, 2000)); });
        Button(pWheel, "Vibrálás (2 mp)", 370, y, delegate { Do(w => w.Sine(40, 80, 2000)); }); y += 36;
        Button(pWheel, "Rugó effekt (5 mp)", 10, y, delegate { Do(w => w.Spring(60, 5000)); });
        Button(pWheel, "FFB motor teszt (10 mp)", 190, y, delegate { if (wheel != null) { Say("FFB motor teszt indul"); engine.SelfTest(); } });
        Button(pWheel, "Gombok beállítása", 370, y, delegate { StartWizard(); });

        // --- Erok lap
        y = 10;
        Slider(pForce, "Teljes erő", gain, ref y, 100, 50);
        Slider(pForce, "Központosító rugó", strength, ref y, 100, 30);
        center.Text = "Központosító rugó bekapcsolva"; Add(pForce, center, 10, y, 300, 24); y += 34;
        var head = new Label(); head.Text = "A játék effektjeinek erőssége (100% = ahogy a játék kéri):"; Add(pForce, head, 10, y, 540, 20); y += 24;
        Slider(pForce, "Állandó erő", sConstant, ref y, 150, 100);
        Slider(pForce, "Rezgés", sPeriodic, ref y, 150, 100);
        Slider(pForce, "Rugó", sSpring, ref y, 150, 100);
        Slider(pForce, "Csillapítás", sDamper, ref y, 150, 100);
        invert.Text = "Játék erő irányának megfordítása"; Add(pForce, invert, 10, y, 280, 24);
        Button(pForce, "Alapértékek", 370, y, delegate
        {
            gain.Value = 50; strength.Value = 30;
            sConstant.Value = sPeriodic.Value = sSpring.Value = sDamper.Value = 100;
        });

        // --- Program lap
        y = 14;
        autostart.Text = "Indítás a Windowszal (a tálcán)"; Add(pApp, autostart, 10, y, 540, 24); y += 30;
        toTray.Text = "A bezárás gomb csak a tálcára teszi a programot"; Add(pApp, toTray, 10, y, 540, 24); y += 30;
        var info = new Label();
        info.Text = "Kicsinyítéskor az ablak a tálcára kerül. A force feedback csak futó WheelLab mellett működik.";
        Add(pApp, info, 10, y, 540, 40); y += 50;
        Button(pApp, "Kilépés", 10, y, delegate { Quit(); });

        // --- kozos resz
        Button(this, "MINDEN ERŐ LE (Esc)", 10, 408, delegate { StopForces(); });
        Button(this, "Napló mentése", 190, 408, delegate { Save(); });
        messages.Multiline = true; messages.ReadOnly = true; messages.ScrollBars = ScrollBars.Vertical;
        Add(this, messages, 10, 446, 560, 184);

        gain.ValueChanged += delegate { Do(w => w.Gain(gain.Value)); Changed(); };
        strength.ValueChanged += delegate { Do(w => w.AutoCenter(center.Checked, strength.Value)); Changed(); };
        center.CheckedChanged += delegate { Do(w => w.AutoCenter(center.Checked, strength.Value)); Changed(); };
        invert.CheckedChanged += delegate { engine.Invert = invert.Checked; Changed(); };
        sConstant.ValueChanged += delegate { engine.ConstantPct = sConstant.Value; Changed(); };
        sPeriodic.ValueChanged += delegate { engine.PeriodicPct = sPeriodic.Value; Changed(); };
        sSpring.ValueChanged += delegate { engine.SpringPct = sSpring.Value; Changed(); };
        sDamper.ValueChanged += delegate { engine.DamperPct = sDamper.Value; Changed(); };
        toTray.CheckedChanged += delegate { Changed(); };

        // --- talca
        var menu = new ContextMenuStrip();
        menu.Items.Add("Megnyitás", null, delegate { ShowWindow(); });
        menu.Items.Add("Minden erő le", null, delegate { StopForces(); });
        menu.Items.Add("Kilépés", null, delegate { Quit(); });
        tray.Icon = SystemIcons.Application; tray.ContextMenuStrip = menu; tray.Visible = true;
        tray.DoubleClick += delegate { ShowWindow(); };
        Resize += delegate { if (WindowState == FormWindowState.Minimized) Hide(); };

        KeyPreview = true;
        KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) StopForces(); };
        var timer = new System.Windows.Forms.Timer(); timer.Interval = 30;
        timer.Tick += delegate { Refresh2(); }; timer.Start();
        saveTimer.Interval = 1000;
        saveTimer.Tick += delegate { saveTimer.Stop(); SaveSettings(); };
        linkTimer.Interval = 2000;
        linkTimer.Tick += delegate { CheckLinks(); };

        LoadSettings();
        autostart.Checked = AutostartOn();
        autostart.CheckedChanged += delegate { SetAutostart(autostart.Checked); };
        loaded = true;

        // alvas utan uj kapcsolat kell
        power = (s, e) =>
        {
            if (e.Mode == PowerModes.Resume && IsHandleCreated) BeginInvoke(new Action(DisconnectWheel));
        };
        SystemEvents.PowerModeChanged += power;

        FormClosing += (s, e) =>
        {
            if (e.CloseReason == CloseReason.UserClosing && toTray.Checked && !quitting) { e.Cancel = true; Hide(); return; }
            Cleanup();
        };
    }

    // a talcan indult, meg sosem lathato ablaknal a FormClosing nem biztos, ezert a Quit is hivja
    void Cleanup()
    {
        if (cleaned) return;
        cleaned = true;
        SystemEvents.PowerModeChanged -= power;
        linkTimer.Stop(); SaveSettings(); tray.Visible = false;
        if (wheel == null) return;
        mixing = false; if (mixer != null) mixer.Join(1000);
        engine.Reset(); wheel.AutoCenter(false, 0); wheel.StopAll(); wheel.Dispose(); wheel = null;
    }

    // talcan indulaskor az ablak nem jelenik meg, de a program csatlakozik
    protected override void SetVisibleCore(bool value)
    {
        if (!started)
        {
            started = true;
            if (!IsHandleCreated) CreateHandle();
            BeginInvoke(new Action(() => { CheckLinks(); linkTimer.Start(); }));
            if (hidden) value = false;
        }
        base.SetVisibleCore(value);
    }

    public void ShowWindow() { Show(); WindowState = FormWindowState.Normal; Activate(); }
    void Quit() { quitting = true; Cleanup(); Close(); Application.Exit(); }
    void Changed() { if (!loaded) return; saveTimer.Stop(); saveTimer.Start(); }

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    bool AutostartOn()
    {
        using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("WheelLab") != null;
    }
    void SetAutostart(bool on)
    {
        try
        {
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                if (on) k.SetValue("WheelLab", "\"" + Application.ExecutablePath + "\" --tray");
                else k.DeleteValue("WheelLab", false);
        }
        catch (Exception ex) { Say("Automatikus indítás beállítása nem sikerült: " + ex.Message); }
    }

    static void Add(Control parent, Control c, int x, int y, int w, int h) { c.SetBounds(x, y, w, h); parent.Controls.Add(c); }
    static TabPage Page(TabControl t, string name)
    {
        var p = new TabPage(name); p.UseVisualStyleBackColor = true; t.TabPages.Add(p); return p;
    }
    void Row(Control parent, string name, ProgressBar bar, ref int y, int max)
    {
        var l = new Label(); l.Text = name; Add(parent, l, 10, y + 2, 80, 20);
        bar.Maximum = max; Add(parent, bar, 100, y, 450, 20); y += 26;
    }
    void Slider(Control parent, string name, TrackBar t, ref int y, int max, int value)
    {
        var l = new Label(); Add(parent, l, 10, y + 5, 165, 20);
        t.Maximum = max; t.TickFrequency = 10; t.ValueChanged += delegate { l.Text = name + ": " + t.Value + "%"; };
        t.Value = value; l.Text = name + ": " + value + "%"; t.AutoSize = false;
        Add(parent, t, 180, y, 370, 32); y += 34;
    }
    void Button(Control parent, string text, int x, int y, EventHandler h)
    {
        var b = new System.Windows.Forms.Button(); b.Text = text; b.Click += h; Add(parent, b, x, y, 170, 30);
    }

    void Say(string s)
    {
        if (IsDisposed || !IsHandleCreated) return;
        if (InvokeRequired) { BeginInvoke(new Action(() => Say(s))); return; }
        messages.AppendText(s + Environment.NewLine);
        lock (log) log.AppendLine("# " + s);
    }

    void Do(Action<Wheel> a) { if (wheel != null) a(wheel); }
    void StopForces() { center.Checked = false; engine.Reset(); Do(w => { w.AutoCenter(false, 0); w.StopAll(); }); engine.Forget(); }

    void CheckLinks()
    {
        if (feeder != null && feeder.Lost)
        {
            feeder.Dispose(); feeder = null; engine.Reset();
            Say("Virtuális vezérlő kapcsolat megszakadt.");
        }
        if (wheel != null && wheel.Lost) DisconnectWheel();
        if (feeder == null) ConnectFeeder();
        if (wheel == null) ConnectWheel();
        string state_ = wheel != null ? "kormány csatlakoztatva" : "nincs kormány";
        tray.Text = "WheelLab - " + state_;
    }

    void ConnectFeeder()
    {
        try
        {
            var f = Feeder.Open();
            if (f == null) { SayOnce(ref feederError, "Virtuális vezérlő nincs telepítve (a tesztek így is működnek)."); return; }
            f.Map = map; f.StartReading(OnFfb); feeder = f; feederError = null;
            Say("Virtuális vezérlő csatlakoztatva.");
        }
        catch (Exception ex) { SayOnce(ref feederError, ex.Message); }
    }

    void ConnectWheel()
    {
        Wheel w = null;
        try
        {
            w = Wheel.Open();
            w.Error += Say;
            w.Sent += d => { lock (log) if (log.Length < 2000000) log.AppendLine("TX " + BitConverter.ToString(d)); };
            w.Packet += OnPacket;
            w.Start();
            w.StopAll(); w.AutoCenter(center.Checked, strength.Value); w.Gain(gain.Value);
            engine.Forget();
            wheel = w; wheelError = null;
            Say("Csatlakozva: " + w.Path);
            timeBeginPeriod(1);
            mixing = true;
            mixer = new Thread(() =>
            {
                while (mixing)
                {
                    try { engine.Tick(w); }
                    catch (Exception ex) { Say("FFB hiba: " + ex.Message); w.Lost = true; break; }
                    Thread.Sleep(4);
                }
            });
            mixer.IsBackground = true; mixer.Start();
        }
        catch (Exception ex)
        {
            if (w != null) w.Dispose();
            SayOnce(ref wheelError, ex.Message);
        }
    }

    void DisconnectWheel()
    {
        if (wheel == null) return;
        mixing = false; if (mixer != null) mixer.Join(1000);
        wheel.Dispose(); wheel = null;
        state = status = null; wizard = -1;
        engine.Forget();
        Say("Kormány kapcsolat megszakadt, újracsatlakozás...");
    }

    // ujraprobalkozasnal ugyanazt a hibat csak egyszer irjuk ki
    void SayOnce(ref string last, string s)
    {
        if (s == last) return;
        last = s; Say(s);
    }

    void OnFfb(byte[] p)
    {
        lock (log) if (log.Length < 2000000) log.AppendLine("FFB " + BitConverter.ToString(p));
        engine.Packet(p);
    }

    void OnPacket(byte[] p)
    {
        if (p[0] == 0x03) state = p; else status = p;
        var f = feeder; if (f != null) f.Push(p);
        if (p.Length > 0 && p[0] != 0x02 && p[0] != 0x03)   // allapot- es tengelyadatok nem kellenek a naploba
            lock (log) if (log.Length < 2000000) log.AppendLine(BitConverter.ToString(p));
    }

    void Refresh2()
    {
        ffb.Text = string.Format("Játék FFB csomagok: {0}   aktív effektek: {1}   erő: {2}", engine.Packets, engine.Active, engine.Output);
        var p = state; if (p == null || p.Length < 5) return;
        int x = (short)(p[1] | (p[2] << 8));
        minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
        int gas = 255 - p[3], brake = 255 - p[4];
        axes.Text = string.Format("Kormány: {0}  (eddigi min {1}, max {2})   Gáz: {3}   Fék: {4}", x, minX, maxX, gas, brake);
        barX.Value = Math.Max(0, Math.Min(4095, x + 2048)); barGas.Value = gas; barBrake.Value = brake;
        int bits = p.Length > 6 ? p[6] & 0x3F : 0;
        Wizard(bits);
        var sb = new StringBuilder("Gombok:");
        for (int i = 0; i < 6; i++)
            if ((bits & (1 << i)) != 0)
                sb.Append(mapped ? " " + Names[map[i]] + " (" + Actions[map[i]] + ")" : " " + (i + 1) + ". jel");
        buttons.Text = sb.ToString();
        var s = status;
        raw.Text = "Nyers: " + BitConverter.ToString(p) + (s == null ? "" : "   állapot: " + BitConverter.ToString(s));
    }

    void StartWizard()
    {
        if (state == null) { Say("Előbb mozdítsd meg a kormányt, hogy jöjjön adat."); return; }
        newMap = new int[] { -1, -1, -1, -1, -1, -1 };
        wizard = 0; held = 0x3F;   // a mar lenyomott gomb nem szamit
        Ask();
    }

    void Ask()
    {
        Say("Nyomd meg: " + Names[wizard] + " - " + Where[wizard] + " gomb (" + Actions[wizard] + ")");
    }

    void Wizard(int bits)
    {
        int pressed = bits & ~held; held = bits;
        if (wizard < 0 || pressed == 0) return;
        for (int i = 0; i < 6; i++)
        {
            if ((pressed & (1 << i)) == 0) continue;
            if (newMap[i] >= 0) { Say("Ez a gomb már " + Names[newMap[i]] + ", nyomj másikat."); return; }
            newMap[i] = wizard;
            Say("  " + Names[wizard] + " = " + (i + 1) + ". jel");
            if (++wizard < 6) { Ask(); return; }
            wizard = -1; map = newMap; mapped = true;
            if (feeder != null) feeder.Map = map;
            SaveSettings();
            Say("Kész. A játékokban: 1=JA, 2=BA, 3=BF, 4=JF, 5=JFU, 6=BFU.");
            return;
        }
    }

    void LoadSettings()
    {
        try
        {
            if (!File.Exists(SettingsFile)) return;
            foreach (var line in File.ReadAllLines(SettingsFile))
            {
                var kv = line.Split('=');
                if (kv.Length != 2) continue;
                int v;
                if (kv[0] == "gain" && int.TryParse(kv[1], out v)) gain.Value = Math.Max(0, Math.Min(100, v));
                if (kv[0] == "spring" && int.TryParse(kv[1], out v)) strength.Value = Math.Max(0, Math.Min(100, v));
                if (kv[0] == "center") center.Checked = kv[1] == "1";
                if (kv[0] == "invert") invert.Checked = kv[1] == "1";
                if (kv[0] == "totray") toTray.Checked = kv[1] == "1";
                if (kv[0] == "constant" && int.TryParse(kv[1], out v)) sConstant.Value = Math.Max(0, Math.Min(150, v));
                if (kv[0] == "periodic" && int.TryParse(kv[1], out v)) sPeriodic.Value = Math.Max(0, Math.Min(150, v));
                if (kv[0] == "springfx" && int.TryParse(kv[1], out v)) sSpring.Value = Math.Max(0, Math.Min(150, v));
                if (kv[0] == "damper" && int.TryParse(kv[1], out v)) sDamper.Value = Math.Max(0, Math.Min(150, v));
                if (kv[0] == "buttons")
                {
                    var m = new int[6]; var parts = kv[1].Split(','); int used = 0;
                    if (parts.Length != 6) continue;
                    for (int i = 0; i < 6; i++)
                        if (int.TryParse(parts[i], out m[i]) && m[i] >= 0 && m[i] < 6) used |= 1 << m[i];
                    if (used == 0x3F) { map = m; mapped = true; }
                }
            }
        }
        catch (Exception ex) { Say("Beállítás betöltése nem sikerült: " + ex.Message); }
    }

    void SaveSettings()
    {
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(SettingsFile));
            var lines = new System.Collections.Generic.List<string> {
                "gain=" + gain.Value, "spring=" + strength.Value,
                "center=" + (center.Checked ? "1" : "0"), "invert=" + (invert.Checked ? "1" : "0"),
                "totray=" + (toTray.Checked ? "1" : "0"),
                "constant=" + sConstant.Value, "periodic=" + sPeriodic.Value,
                "springfx=" + sSpring.Value, "damper=" + sDamper.Value };
            if (mapped) lines.Add("buttons=" + string.Join(",", Array.ConvertAll(map, i => i.ToString())));
            File.WriteAllLines(SettingsFile, lines.ToArray());
        }
        catch (Exception ex) { Say("Beállítás mentése nem sikerült: " + ex.Message); }
    }

    void Save()
    {
        string f = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "wheellab_log.txt");
        lock (log) File.WriteAllText(f, log.ToString(), Encoding.UTF8);
        Say("Napló mentve: " + f);
    }

    [STAThread]
    static void Main(string[] args)
    {
        // egyszerre csak egy peldany futhat; a masodik elohozza az elsot
        bool first;
        using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\WheelLab.Show", out first))
        {
            if (!first) { show.Set(); return; }
            Application.EnableVisualStyles();
            var form = new MainForm(Array.IndexOf(args, "--tray") >= 0);
            var t = new Thread(() =>
            {
                while (true)
                {
                    show.WaitOne();
                    if (form.IsDisposed) break;
                    try { form.BeginInvoke(new Action(form.ShowWindow)); } catch (InvalidOperationException) { }
                }
            });
            t.IsBackground = true; t.Start();
            Application.Run(form);
        }
    }
}
