// WheelLab - foablak
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("WheelLab")]
[assembly: AssemblyProduct("WheelLab")]
[assembly: AssemblyDescription("Logitech WingMan Formula Force for Windows 10/11")]
[assembly: AssemblyCopyright("Copyright (c) 2026 drneelix")]
[assembly: AssemblyVersion("0.7.0.0")]

sealed class MainForm : Form
{
    const string Version = "0.7";

    Wheel wheel;
    Feeder feeder;
    readonly FfbEngine engine = new FfbEngine();
    volatile bool mixing;
    Thread mixer;
    [DllImport("winmm.dll")] static extern int timeBeginPeriod(int ms);
    byte[] state, status;
    readonly StringBuilder log = new StringBuilder();

    // vezerlok
    readonly Panel side = new Panel();
    readonly List<Panel> pages = new List<Panel>();
    readonly List<NavButton> nav = new List<NavButton>();
    readonly StatusLine stWheel = new StatusLine(), stVirtual = new StatusLine();
    readonly Meter mSteer = new Meter(), mGas = new Meter(), mBrake = new Meter();
    readonly Label vSteer = new Label(), vGas = new Label(), vBrake = new Label();
    readonly Chip[] chips = new Chip[6];
    readonly Label wizardText = new Label(), ffb = new Label(), raw = new Label();
    readonly Slider gain = new Slider(), strength = new Slider(), sConstant = new Slider(), sPeriodic = new Slider(), sSpring = new Slider(), sDamper = new Slider();
    readonly Toggle center = new Toggle(), invert = new Toggle(), autostart = new Toggle(), toTray = new Toggle();
    readonly ComboBox cbLang = new ComboBox(), cbTheme = new ComboBox();
    readonly TextBox messages = new TextBox();
    readonly RichTextBox help = new RichTextBox();
    readonly ToolTip tips = new ToolTip();
    readonly List<Action> translate = new List<Action>();   // nyelvvaltaskor ujra lefutnak

    readonly NotifyIcon tray = new NotifyIcon();
    Icon iconOn, iconOff;
    readonly System.Windows.Forms.Timer saveTimer = new System.Windows.Forms.Timer(), linkTimer = new System.Windows.Forms.Timer();
    bool hidden, started, loaded, quitting, cleaned, filling;
    PowerModeChangedEventHandler power;
    UserPreferenceChangedEventHandler preference;
    string wheelError, feederError, language;

    int[] map = { 5, 4, 2, 3, 1, 0 };   // megmert kiosztas: fizikai bit -> virtualis gomb
    int wizard = -1, held;
    int[] newMap;
    static readonly string SettingsFile = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WheelLab", "settings.ini");

    public MainForm(bool startHidden)
    {
        hidden = startHidden;
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
        Text = "WheelLab";
        Font = new Font("Segoe UI", 9.75f);
        ClientSize = new Size(880, 600);
        FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        iconOn = LoadIcon("wheellab.ico", SystemInformation.SmallIconSize);
        iconOff = LoadIcon("wheellab-off.ico", SystemInformation.SmallIconSize);
        Icon = LoadIcon("wheellab.ico", new Size(48, 48));

        BuildSide();
        BuildWheelPage(NewPage("nav.wheel", "\uE7FC"));
        BuildForcesPage(NewPage("nav.forces", "\uE9E9"));
        BuildSettingsPage(NewPage("nav.settings", "\uE713"));
        BuildLogPage(NewPage("nav.log", "\uE8FD"));
        BuildHelpPage(NewPage("nav.help", "\uE897"));
        ResumeLayout(false);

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
        Tr(menu.Items.Add("", null, delegate { ShowWindow(); }), "tray.open");
        Tr(menu.Items.Add("", null, delegate { StopForces(); }), "tray.stop");
        Tr(menu.Items.Add("", null, delegate { Quit(); }), "tray.exit");
        tray.ContextMenuStrip = menu; tray.Icon = iconOff; tray.Text = "WheelLab"; tray.Visible = true;
        tray.DoubleClick += delegate { ShowWindow(); };
        Resize += delegate { if (WindowState == FormWindowState.Minimized) Hide(); };

        KeyPreview = true;
        KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Escape) StopForces();
            else if (e.KeyCode == Keys.F1) nav[nav.Count - 1].Checked = true;
        };
        var timer = new System.Windows.Forms.Timer(); timer.Interval = 30;
        timer.Tick += delegate { Refresh2(); }; timer.Start();
        saveTimer.Interval = 1000;
        saveTimer.Tick += delegate { saveTimer.Stop(); SaveSettings(); };
        linkTimer.Interval = 2000;
        linkTimer.Tick += delegate { CheckLinks(); };

        gain.Value = 50; strength.Value = 30;
        sConstant.Value = sPeriodic.Value = sSpring.Value = sDamper.Value = 100;
        LoadSettings();
        autostart.Checked = AutostartOn();
        autostart.CheckedChanged += delegate { SetAutostart(autostart.Checked); };
        Retranslate();
        ApplyTheme();
        nav[0].Checked = true;
        cbLang.SelectedIndexChanged += delegate
        {
            if (filling || cbLang.SelectedIndex < 0) return;
            language = L.Languages()[cbLang.SelectedIndex].Key;
            L.Use(language); Retranslate(); Changed();
        };
        cbTheme.SelectedIndexChanged += delegate
        {
            if (filling || cbTheme.SelectedIndex < 0) return;
            Theme.Mode = new[] { "system", "light", "dark" }[cbTheme.SelectedIndex];
            ApplyTheme(); Changed();
        };
        loaded = true;

        // alvas utan uj kapcsolat kell
        power = (s, e) =>
        {
            if (e.Mode == PowerModes.Resume && IsHandleCreated) BeginInvoke(new Action(DisconnectWheel));
        };
        SystemEvents.PowerModeChanged += power;
        preference = (s, e) =>
        {
            if (e.Category == UserPreferenceCategory.General && IsHandleCreated) BeginInvoke(new Action(ApplyTheme));
        };
        SystemEvents.UserPreferenceChanged += preference;

        FormClosing += (s, e) =>
        {
            if (e.CloseReason == CloseReason.UserClosing && toTray.Checked && !quitting) { e.Cancel = true; Hide(); return; }
            Cleanup();
        };
    }

    static Icon LoadIcon(string name, Size size)
    {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            return s == null ? SystemIcons.Application : new Icon(s, size);
    }

    // ---------------- felulet ----------------

    static void Add(Control parent, Control c, int x, int y, int w, int h) { c.SetBounds(x, y, w, h); parent.Controls.Add(c); }

    void Tr(Control c, string key) { translate.Add(delegate { c.Text = L.T(key); c.AccessibleName = c.Text; }); }
    void Tr(ToolStripItem i, string key) { translate.Add(delegate { i.Text = L.T(key); }); }
    void Tip(Control c, string key) { translate.Add(delegate { tips.SetToolTip(c, L.T(key)); }); }

    Label Text_(Control parent, string key, int x, int y, int w, int h)
    {
        var l = new Label(); l.UseMnemonic = false; Add(parent, l, x, y, w, h);
        if (key != null) Tr(l, key);
        return l;
    }

    FlatButton Btn(Control parent, string key, int x, int y, int w, EventHandler h)
    {
        var b = new FlatButton(); b.Click += h; Add(parent, b, x, y, w, 34); Tr(b, key);
        return b;
    }

    Card NewCard(Control parent, string key, int y, int h)
    {
        var c = new Card(); Add(parent, c, 20, y, 640, h);
        if (key != null) Tr(c, key);
        return c;
    }

    void BuildSide()
    {
        Add(this, side, 0, 0, 200, 600);
        var logo = new PictureBox(); logo.SizeMode = PictureBoxSizeMode.Zoom;
        logo.Image = LoadIcon("wheellab.ico", new Size(48, 48)).ToBitmap();
        Add(side, logo, 14, 16, 36, 36);
        var title = new Label(); title.Text = "WheelLab"; title.Font = new Font("Segoe UI Semibold", 14f);
        Add(side, title, 56, 14, 140, 26);
        var ver = new Label(); ver.Text = "v" + Version; ver.Tag = "muted"; Add(side, ver, 58, 40, 100, 18);
        Add(side, stWheel, 14, 448, 176, 34);
        Add(side, stVirtual, 14, 482, 176, 34);
        var stop = Btn(side, "btn.stopall", 12, 548, 176, delegate { StopForces(); });
        stop.Danger = true; Tip(stop, "tip.stopall");
    }

    Panel NewPage(string key, string glyph)
    {
        var page = new Panel(); page.Visible = false; Add(this, page, 200, 0, 680, 600);
        pages.Add(page);
        var title = new Label(); title.Font = new Font("Segoe UI Semibold", 16f); Add(page, title, 17, 14, 640, 34); Tr(title, key);
        var n = new NavButton(); n.Glyph = glyph; Add(side, n, 8, 76 + nav.Count * 42, 184, 38); Tr(n, key);
        n.CheckedChanged += delegate { page.Visible = n.Checked; };
        nav.Add(n);
        return page;
    }

    void Axis(Control card, string key, Meter m, Label value, int y)
    {
        Text_(card, key, 14, y, 100, 22);
        Add(card, m, 120, y, 440, 22);
        value.TextAlign = ContentAlignment.TopRight; value.Tag = "muted"; Add(card, value, 566, y, 60, 22);
    }

    void BuildWheelPage(Panel p)
    {
        var axes = NewCard(p, "card.axes", 58, 132);
        mSteer.Centered = true; mSteer.Value = 0.5;
        Axis(axes, "axis.steer", mSteer, vSteer, 40); Axis(axes, "axis.gas", mGas, vGas, 68); Axis(axes, "axis.brake", mBrake, vBrake, 96);

        var buttons = NewCard(p, "card.buttons", 202, 180);
        for (int i = 0; i < 6; i++)
        {
            int n = i;
            var c = chips[i] = new Chip();
            // balrol jobbra: BFU, BF, BA | JA, JF, JFU
            int[] pos = { 3, 2, 1, 4, 5, 0 };   // virtualis gomb (JA, BA, BF, JF, JFU, BFU) -> oszlop
            Add(buttons, c, 14 + pos[n] * 104, 40, 92, 44);
            translate.Add(delegate { c.Text = L.T("btn." + n + ".name") + "\n" + L.T("btn." + n + ".action"); });
        }
        wizardText.Tag = "muted"; Add(buttons, wizardText, 14, 92, 612, 40);
        translate.Add(delegate { if (wizard >= 0) Ask(); else wizardText.Text = L.T("wizard.idle"); });
        var wb = Btn(buttons, "btn.wizard", 14, 134, 200, delegate { StartWizard(); }); Tip(wb, "tip.wizard");

        var tests = NewCard(p, "card.tests", 394, 190);
        Btn(tests, "test.a", 14, 42, 196, delegate { Do(w => w.Constant(40, 2000)); });
        Btn(tests, "test.b", 222, 42, 196, delegate { Do(w => w.Constant(-40, 2000)); });
        Btn(tests, "test.vibrate", 430, 42, 196, delegate { Do(w => w.Sine(40, 80, 2000)); });
        Btn(tests, "test.spring", 14, 86, 196, delegate { Do(w => w.Spring(60, 5000)); });
        var motor = Btn(tests, "test.motor", 222, 86, 404, delegate { if (wheel != null) { Say(L.T("msg.motortest")); engine.SelfTest(); } });
        motor.Primary = true; Tip(motor, "tip.motor");
        ffb.Tag = "muted"; Add(tests, ffb, 14, 134, 612, 40);
    }

    void SliderRow(Control card, string key, string tip, Slider s, int y, int max)
    {
        var name = Text_(card, key, 14, y + 3, 180, 22);
        s.Maximum = max; Add(card, s, 196, y, 364, 28);
        var v = new Label(); v.TextAlign = ContentAlignment.TopRight; Add(card, v, 562, y + 3, 62, 22);
        EventHandler show = delegate { v.Text = s.Value + "%"; };
        s.ValueChanged += show; translate.Add(delegate { show(s, EventArgs.Empty); s.AccessibleName = L.T(key); });
        Tip(s, tip); Tip(name, tip);
    }

    void Switch(Control parent, Toggle t, string key, int x, int y, int w) { Add(parent, t, x, y, w, 30); Tr(t, key); }

    void BuildForcesPage(Panel p)
    {
        var wheelCard = NewCard(p, "card.base", 58, 154);
        SliderRow(wheelCard, "slider.gain", "tip.gain", gain, 40, 100);
        SliderRow(wheelCard, "slider.center", "tip.center", strength, 76, 100);
        Switch(wheelCard, center, "toggle.center", 14, 114, 500);

        var fx = NewCard(p, "card.effects", 224, 192);
        SliderRow(fx, "slider.constant", "tip.constant", sConstant, 40, 150);
        SliderRow(fx, "slider.periodic", "tip.periodic", sPeriodic, 76, 150);
        SliderRow(fx, "slider.spring", "tip.spring", sSpring, 112, 150);
        SliderRow(fx, "slider.damper", "tip.damper", sDamper, 148, 150);

        var more = NewCard(p, null, 428, 58);
        Switch(more, invert, "toggle.invert", 14, 14, 390); Tip(invert, "tip.invert");
        Btn(more, "btn.defaults", 430, 12, 196, delegate
        {
            gain.Value = 50; strength.Value = 30;
            sConstant.Value = sPeriodic.Value = sSpring.Value = sDamper.Value = 100;
        });
    }

    void Combo(Control parent, ComboBox c, string key, int y)
    {
        Text_(parent, key, 14, y + 4, 200, 22);
        c.DropDownStyle = ComboBoxStyle.DropDownList; c.FlatStyle = FlatStyle.Flat;
        Add(parent, c, 220, y, 260, 28);
        translate.Add(delegate { c.AccessibleName = L.T(key); });
    }

    void BuildSettingsPage(Panel p)
    {
        var look = NewCard(p, "card.look", 58, 122);
        Combo(look, cbLang, "label.language", 42);
        Combo(look, cbTheme, "label.theme", 78);
        translate.Add(delegate
        {
            filling = true;
            cbLang.Items.Clear();
            var list = L.Languages();
            foreach (var l in list) cbLang.Items.Add(l.Value);
            cbLang.SelectedIndex = list.FindIndex(l => string.Equals(l.Key, L.Code, StringComparison.OrdinalIgnoreCase));
            cbTheme.Items.Clear();
            cbTheme.Items.AddRange(new object[] { L.T("theme.system"), L.T("theme.light"), L.T("theme.dark") });
            cbTheme.SelectedIndex = Theme.Mode == "light" ? 1 : Theme.Mode == "dark" ? 2 : 0;
            filling = false;
        });

        var boot = NewCard(p, "card.startup", 192, 210);
        Switch(boot, autostart, "toggle.autostart", 14, 40, 612);
        Switch(boot, toTray, "toggle.totray", 14, 76, 612);
        Text_(boot, "settings.note", 14, 114, 612, 40).Tag = "muted";
        Btn(boot, "btn.exit", 14, 160, 200, delegate { Quit(); });
    }

    void BuildLogPage(Panel p)
    {
        var card = NewCard(p, null, 58, 476);
        messages.Multiline = true; messages.ReadOnly = true; messages.ScrollBars = ScrollBars.Vertical;
        messages.BorderStyle = BorderStyle.None;
        Add(card, messages, 14, 14, 612, 420);
        raw.Tag = "muted"; raw.Font = new Font("Consolas", 8.5f); Add(card, raw, 14, 446, 612, 20);
        Btn(p, "btn.savelog", 20, 548, 200, delegate { Save(); });
    }

    void BuildHelpPage(Panel p)
    {
        var card = NewCard(p, null, 58, 526);
        help.ReadOnly = true; help.BorderStyle = BorderStyle.None; help.ScrollBars = RichTextBoxScrollBars.Vertical;
        help.DetectUrls = false;
        Add(card, help, 16, 14, 610, 498);
        translate.Add(FillHelp);
    }

    readonly Font helpHead = new Font("Segoe UI Semibold", 11.5f);

    void FillHelp()
    {
        help.Clear();
        for (int i = 1; L.Has("help." + i + ".title"); i++)
            {
                help.SelectionFont = helpHead; help.AppendText(L.T("help." + i + ".title") + "\n");
                help.SelectionFont = help.Font; help.AppendText(L.T("help." + i + ".text") + "\n\n");
            }
        help.Select(0, 0); help.ScrollToCaret();
    }

    void Retranslate()
    {
        foreach (var a in translate) a();
        UpdateStatus();
    }

    void UpdateStatus()
    {
        stWheel.On = wheel != null; stWheel.Text = L.T(wheel != null ? "status.wheel.on" : "status.wheel.off");
        stVirtual.On = feeder != null; stVirtual.Text = L.T(feeder != null ? "status.virtual.on" : "status.virtual.off");
        var icon = wheel != null ? iconOn : iconOff;
        if (tray.Icon != icon) tray.Icon = icon;
        string t = "WheelLab - " + stWheel.Text;
        tray.Text = t.Length > 63 ? t.Substring(0, 63) : t;   // a NotifyIcon korlatja
    }

    void ApplyTheme()
    {
        Theme.Load();
        BackColor = Theme.Back; ForeColor = Theme.Text;
        side.BackColor = Theme.Side;
        foreach (var page in pages) page.BackColor = Theme.Back;
        Paint_(this);
        if (IsHandleCreated) Theme.TitleBar(Handle);
        FillHelp();
        Invalidate(true);
    }

    void Paint_(Control root)
    {
        foreach (Control c in root.Controls)
        {
            if (c is Card) c.BackColor = Theme.Card;
            if (c is TextBox || c is RichTextBox) { c.BackColor = Theme.Card; c.ForeColor = Theme.Text; Theme.ScrollBars(c); }
            else if (c is ComboBox) { c.BackColor = Theme.Field; c.ForeColor = Theme.Text; }
            else if (c is Label) c.ForeColor = (c.Tag as string) == "muted" ? Theme.Muted : Theme.Text;
            Paint_(c);
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.TitleBar(Handle);
    }

    // ---------------- mukodes ----------------

    // a talcan indult, meg sosem lathato ablaknal a FormClosing nem biztos, ezert a Quit is hivja
    void Cleanup()
    {
        if (cleaned) return;
        cleaned = true;
        SystemEvents.PowerModeChanged -= power;
        SystemEvents.UserPreferenceChanged -= preference;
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
            BeginInvoke(new Action(() => { ApplyTheme(); CheckLinks(); linkTimer.Start(); }));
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
        catch (Exception ex) { Say(L.F("msg.autostart.error", ex.Message)); }
    }

    void Say(string s)
    {
        if (IsDisposed) return;
        if (IsHandleCreated && InvokeRequired) { BeginInvoke(new Action(() => Say(s))); return; }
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
            Say(L.T("msg.virtual.lost"));
        }
        if (wheel != null && wheel.Lost) DisconnectWheel();
        if (feeder == null) ConnectFeeder();
        if (wheel == null) ConnectWheel();
        UpdateStatus();
    }

    void ConnectFeeder()
    {
        try
        {
            var f = Feeder.Open();
            if (f == null) { SayOnce(ref feederError, L.T("msg.virtual.missing")); return; }
            f.Map = map; f.StartReading(OnFfb); feeder = f; feederError = null;
            Say(L.T("msg.virtual.on"));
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
            Say(L.F("msg.wheel.on", w.Path));
            timeBeginPeriod(1);
            mixing = true;
            mixer = new Thread(() =>
            {
                while (mixing)
                {
                    try { engine.Tick(w); }
                    catch (Exception ex) { Say(L.F("msg.ffb.error", ex.Message)); w.Lost = true; break; }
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
        Say(L.T("msg.wheel.lost"));
        UpdateStatus();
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
        if (!Visible && wizard < 0) return;
        ffb.Text = L.F("ffb.state", engine.Packets, engine.Active, engine.Output);
        var p = state;
        if (p == null || p.Length < 5)
        {
            foreach (var c in chips) c.Lit = false;
            return;
        }
        int x = (short)(p[1] | (p[2] << 8));
        int gas = 255 - p[3], brake = 255 - p[4];
        mSteer.Value = (x + 2048) / 4095.0; mGas.Value = gas / 255.0; mBrake.Value = brake / 255.0;
        vSteer.Text = x.ToString(); vGas.Text = gas.ToString(); vBrake.Text = brake.ToString();
        int bits = p.Length > 6 ? p[6] & 0x3F : 0;
        Wizard(bits);
        for (int v = 0; v < 6; v++)
        {
            bool lit = false;
            for (int i = 0; i < 6; i++) if (map[i] == v && (bits & (1 << i)) != 0) lit = true;
            chips[v].Lit = lit;
        }
        var s = status;
        raw.Text = L.F("log.raw", BitConverter.ToString(p)) + (s == null ? "" : "   " + L.F("log.rawstatus", BitConverter.ToString(s)));
    }

    static string ButtonName(int i) { return L.T("btn." + i + ".name"); }

    void StartWizard()
    {
        if (state == null) { Say(L.T("wizard.nodata")); wizardText.Text = L.T("wizard.nodata"); return; }
        newMap = new int[] { -1, -1, -1, -1, -1, -1 };
        wizard = 0; held = 0x3F;   // a mar lenyomott gomb nem szamit
        Ask();
    }

    void Ask()
    {
        wizardText.Text = L.F("wizard.ask", ButtonName(wizard), L.T("btn." + wizard + ".where"), L.T("btn." + wizard + ".action"));
        Say(wizardText.Text);
    }

    void Wizard(int bits)
    {
        int pressed = bits & ~held; held = bits;
        if (wizard < 0 || pressed == 0) return;
        for (int i = 0; i < 6; i++)
        {
            if ((pressed & (1 << i)) == 0) continue;
            if (newMap[i] >= 0) { Say(L.F("wizard.taken", ButtonName(newMap[i]))); return; }
            newMap[i] = wizard;
            Say("  " + L.F("wizard.got", ButtonName(wizard), i + 1));
            if (++wizard < 6) { Ask(); return; }
            wizard = -1; map = newMap;
            if (feeder != null) feeder.Map = map;
            SaveSettings();
            wizardText.Text = L.F("wizard.done", string.Join(", ", new[] { ButtonName(0), ButtonName(1), ButtonName(2), ButtonName(3), ButtonName(4), ButtonName(5) }));
            Say(wizardText.Text);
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
                if (kv[0] == "lang") { language = kv[1]; L.Use(language); }
                if (kv[0] == "theme" && (kv[1] == "light" || kv[1] == "dark" || kv[1] == "system")) Theme.Mode = kv[1];
                if (kv[0] == "buttons")
                {
                    var m = new int[6]; var parts = kv[1].Split(','); int used = 0;
                    if (parts.Length != 6) continue;
                    for (int i = 0; i < 6; i++)
                        if (int.TryParse(parts[i], out m[i]) && m[i] >= 0 && m[i] < 6) used |= 1 << m[i];
                    if (used == 0x3F) map = m;
                }
            }
        }
        catch (Exception ex) { Say(L.F("msg.load.error", ex.Message)); }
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
            if (language != null) lines.Add("lang=" + language);
            lines.Add("theme=" + Theme.Mode);
            lines.Add("buttons=" + string.Join(",", Array.ConvertAll(map, i => i.ToString())));
            File.WriteAllLines(SettingsFile, lines.ToArray());
        }
        catch (Exception ex) { Say(L.F("msg.save.error", ex.Message)); }
    }

    void Save()
    {
        string f = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "wheellab_log.txt");
        lock (log) File.WriteAllText(f, log.ToString(), Encoding.UTF8);
        Say(L.F("msg.logsaved", f));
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
