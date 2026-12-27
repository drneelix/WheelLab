// WheelLab - tema es sajat vezerlok (Windows 11 stilus)
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

static class Theme
{
    public static string Mode = "system";   // system | light | dark
    public static bool Dark;
    public static Color Back, Side, Card, Border, Text, Muted, Accent, OnAccent, Track, Hover, Field, Good, Bad;

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string app, string id);

    static object Reg(string key, string value)
    {
        try { using (var k = Registry.CurrentUser.OpenSubKey(key)) return k == null ? null : k.GetValue(value); }
        catch (Exception) { return null; }
    }

    public static void Load()
    {
        object light = Reg(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme");
        Dark = Mode == "dark" || (Mode == "system" && light is int && (int)light == 0);
        object acc = Reg(@"Software\Microsoft\Windows\DWM", "AccentColor");   // ABGR
        Color a = Color.FromArgb(0, 103, 192);
        if (acc is int) { int v = (int)acc; a = Color.FromArgb(v & 255, (v >> 8) & 255, (v >> 16) & 255); }
        // sotet hatteren vilagosabb, vilagoson sotetebb kiemeloszin kell
        if (Dark && Luma(a) < 140) a = Mix(a, Color.White, 0.45);
        if (!Dark && Luma(a) > 150) a = Mix(a, Color.Black, 0.35);
        Accent = a; OnAccent = Luma(a) > 140 ? Color.Black : Color.White;
        Back = Dark ? C(32, 32, 32) : C(243, 243, 243);
        Side = Dark ? C(25, 25, 25) : C(234, 234, 236);
        Card = Dark ? C(43, 43, 43) : C(255, 255, 255);
        Field = Dark ? C(52, 52, 52) : C(251, 251, 251);
        Border = Dark ? C(62, 62, 62) : C(222, 222, 222);
        Text = Dark ? C(255, 255, 255) : C(27, 27, 27);
        Muted = Dark ? C(178, 178, 178) : C(95, 95, 95);
        Track = Dark ? C(78, 78, 78) : C(214, 214, 214);
        Hover = Dark ? C(61, 61, 61) : C(237, 237, 237);
        Good = Dark ? C(108, 203, 95) : C(15, 123, 15);
        Bad = Dark ? C(255, 153, 164) : C(196, 43, 28);
    }

    static Color C(int r, int g, int b) { return Color.FromArgb(r, g, b); }
    static int Luma(Color c) { return (c.R * 299 + c.G * 587 + c.B * 114) / 1000; }
    public static Color Mix(Color a, Color b, double t)
    {
        return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    }

    public static void TitleBar(IntPtr handle)
    {
        try { int v = Dark ? 1 : 0; DwmSetWindowAttribute(handle, 20, ref v, 4); }
        catch (DllNotFoundException) { }
    }

    public static void ScrollBars(Control c)
    {
        try { if (c.IsHandleCreated) SetWindowTheme(c.Handle, Dark ? "DarkMode_Explorer" : "Explorer", null); }
        catch (DllNotFoundException) { }
    }
}

static class Draw
{
    public static GraphicsPath Round(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = Math.Max(1, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static void Fill(Graphics g, RectangleF r, float radius, Color fill)
    {
        using (var p = Round(r, radius)) using (var b = new SolidBrush(fill)) g.FillPath(b, p);
    }

    public static void Box(Graphics g, RectangleF r, float radius, Color fill, Color border)
    {
        using (var p = Round(r, radius))
        using (var b = new SolidBrush(fill)) using (var pen = new Pen(border)) { g.FillPath(b, p); g.DrawPath(pen, p); }
    }

    public static float Prepare(Graphics g, Control c)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(c.Parent != null ? c.Parent.BackColor : Theme.Back);
        return g.DpiX / 96f;
    }
}

// lekerekitett kartya cimmel
class Card : Panel
{
    public Card() { DoubleBuffered = true; ResizeRedraw = true; }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics; float s = Draw.Prepare(g, this);
        Draw.Box(g, new RectangleF(0, 0, Width - 1, Height - 1), 8 * s, Theme.Card, Theme.Border);
        if (Text.Length > 0)
            using (var f = new Font("Segoe UI Semibold", 10f))
                TextRenderer.DrawText(g, Text, f, new Point((int)(14 * s), (int)(10 * s)), Theme.Text, TextFormatFlags.NoPrefix);
    }
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
}

class FlatButton : Button
{
    public bool Primary, Danger;
    bool hover, down;
    public FlatButton() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; float s = Draw.Prepare(g, this);
        Color fill = Primary ? Theme.Accent : Theme.Field, text = Primary ? Theme.OnAccent : Danger ? Theme.Bad : Theme.Text;
        if (hover) fill = Primary ? Theme.Mix(Theme.Accent, Theme.Back, 0.12) : Theme.Hover;
        if (down) fill = Theme.Mix(fill, Theme.Back, 0.3);
        var r = new RectangleF(0.5f, 0.5f, Width - 2, Height - 2);
        Draw.Box(g, r, 5 * s, fill, Danger ? Theme.Bad : Primary ? fill : Theme.Border);
        if (Focused && ShowFocusCues)
            using (var p = Draw.Round(RectangleF.Inflate(r, -2 * s, -2 * s), 4 * s)) using (var pen = new Pen(text, s)) g.DrawPath(pen, p);
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
    }
}

// kapcsolo (CheckBox alapon, billentyuzettel is mukodik)
class Toggle : CheckBox
{
    public Toggle() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); AutoSize = false; }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; float s = Draw.Prepare(g, this);
        var r = new RectangleF(1, Height / 2f - 10 * s, 40 * s, 20 * s);
        if (Checked) Draw.Fill(g, r, 10 * s, Theme.Accent);
        else Draw.Box(g, r, 10 * s, Parent.BackColor, Theme.Muted);
        float d = 12 * s;
        using (var b = new SolidBrush(Checked ? Theme.OnAccent : Theme.Muted))
            g.FillEllipse(b, Checked ? r.Right - d - 4 * s : r.X + 4 * s, r.Y + 4 * s, d, d);
        var t = new Rectangle((int)(50 * s), 0, Width - (int)(50 * s), Height);
        TextRenderer.DrawText(g, Text, Font, t, Theme.Text,
            TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, t);
    }
}

class Slider : Control
{
    int value;
    public int Maximum = 100;
    public event EventHandler ValueChanged;
    public Slider()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
        TabStop = true; AccessibleRole = AccessibleRole.Slider;
    }
    public int Value
    {
        get { return value; }
        set
        {
            int v = Math.Max(0, Math.Min(Maximum, value));
            if (v == this.value) return;
            this.value = v; Invalidate();
            if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
        }
    }
    void FromMouse(int x)
    {
        float pad = Height / 2f;
        Value = (int)Math.Round((x - pad) * Maximum / Math.Max(1, Width - 2 * pad));
    }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { Focus(); FromMouse(e.X); } base.OnMouseDown(e); }
    protected override void OnMouseMove(MouseEventArgs e) { if (e.Button == MouseButtons.Left) FromMouse(e.X); base.OnMouseMove(e); }
    protected override bool IsInputKey(Keys k)
    {
        return k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down || base.IsInputKey(k);
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down) Value--;
        else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up) Value++;
        else if (e.KeyCode == Keys.PageDown) Value -= 10;
        else if (e.KeyCode == Keys.PageUp) Value += 10;
        else if (e.KeyCode == Keys.Home) Value = 0;
        else if (e.KeyCode == Keys.End) Value = Maximum;
        base.OnKeyDown(e);
    }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; float s = Draw.Prepare(g, this);
        float pad = Height / 2f, mid = Height / 2f, x = pad + (Width - 2 * pad) * value / Maximum;
        Draw.Fill(g, new RectangleF(pad, mid - 2 * s, Width - 2 * pad, 4 * s), 2 * s, Theme.Track);
        if (x > pad) Draw.Fill(g, new RectangleF(pad, mid - 2 * s, x - pad, 4 * s), 2 * s, Theme.Accent);
        float r = 9 * s;
        Draw.Box(g, new RectangleF(x - r, mid - r, 2 * r, 2 * r), r, Theme.Dark ? Theme.Hover : Color.White, Focused ? Theme.Text : Theme.Border);
        float d = (Focused || Capture ? 6 : 5) * s;
        using (var b = new SolidBrush(Theme.Accent)) g.FillEllipse(b, x - d, mid - d, 2 * d, 2 * d);
    }
}

// tengelyjelzo sav; Centered: kozeprol indul (kormany)
class Meter : Control
{
    double value = 0;
    public bool Centered;
    public Meter() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); TabStop = false; }
    public double Value   // 0..1
    {
        set { double v = Math.Max(0, Math.Min(1, value)); if (Math.Abs(v - this.value) > 0.001) { this.value = v; Invalidate(); } }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; float s = Draw.Prepare(g, this);
        float h = 8 * s, y = (Height - h) / 2f;
        Draw.Fill(g, new RectangleF(0, y, Width, h), h / 2, Theme.Track);
        if (Centered)
        {
            float mid = Width / 2f, x = (float)(value * Width);
            if (Math.Abs(x - mid) > 1) Draw.Fill(g, new RectangleF(Math.Min(x, mid), y, Math.Abs(x - mid), h), 2 * s, Theme.Accent);
            Draw.Fill(g, new RectangleF(Math.Max(0, Math.Min(Width - 4 * s, x - 2 * s)), y - 4 * s, 4 * s, h + 8 * s), 2 * s, Theme.Text);
        }
        else if (value > 0.005) Draw.Fill(g, new RectangleF(0, y, (float)(Width * value), h), h / 2, Theme.Accent);
    }
}

// kormanygomb jelzese
class Chip : Control
{
    bool lit;
    public Chip() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); TabStop = false; }
    public bool Lit { set { if (value != lit) { lit = value; Invalidate(); } } }
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; float s = Draw.Prepare(g, this);
        Draw.Box(g, new RectangleF(0.5f, 0.5f, Width - 2, Height - 2), 6 * s, lit ? Theme.Accent : Theme.Field, lit ? Theme.Accent : Theme.Border);
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, lit ? Theme.OnAccent : Theme.Text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
    }
}

// oldalsavi menupont (RadioButton alapon)
class NavButton : RadioButton
{
    public string Glyph = "";   // Segoe MDL2 Assets
    bool hover;
    public NavButton() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); AutoSize = false; Appearance = Appearance.Button; }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; float s = Draw.Prepare(g, this);
        if (Checked || hover) Draw.Fill(g, new RectangleF(0, 1, Width - 1, Height - 2), 6 * s, Checked ? Theme.Card : Theme.Hover);
        if (Checked) Draw.Fill(g, new RectangleF(0, Height / 2f - 9 * s, 3 * s, 18 * s), 1.5f * s, Theme.Accent);
        using (var f = new Font("Segoe MDL2 Assets", 12f))
            if (f.Name == "Segoe MDL2 Assets")
                TextRenderer.DrawText(g, Glyph, f, new Rectangle((int)(10 * s), 0, (int)(28 * s), Height), Theme.Text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        var t = new Rectangle((int)(46 * s), 0, Width - (int)(46 * s), Height);
        TextRenderer.DrawText(g, Text, Font, t, Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, t);
    }
}

// allapotjelzo pont + szoveg
class StatusLine : Control
{
    bool on;
    public StatusLine() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); TabStop = false; }
    public bool On { set { if (value != on) { on = value; Invalidate(); } } }
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; float s = Draw.Prepare(g, this);
        using (var b = new SolidBrush(on ? Theme.Good : Theme.Bad)) g.FillEllipse(b, 2 * s, Height / 2f - 4 * s, 8 * s, 8 * s);
        TextRenderer.DrawText(g, Text, Font, new Rectangle((int)(16 * s), 0, Width - (int)(16 * s), Height), Theme.Muted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
    }
}
