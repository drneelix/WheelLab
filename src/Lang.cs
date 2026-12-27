// WheelLab - nyelvi fajlok kezelese / localization
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

// Nyelvi fajl: UTF-8, soronkent "kulcs = szoveg", '#' megjegyzes, \n uj sor.
// Beepitett: lang\*.lang (forditaskor kerul az exe-be). Kulso fajlok, ujraforditas nelkul:
// <exe mappaja>\lang\xx.lang es %APPDATA%\WheelLab\lang\xx.lang
static class L
{
    static readonly Dictionary<string, Dictionary<string, string>> all =
        new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
    static Dictionary<string, string> current, english;
    public static string Code { get; private set; }

    static L()
    {
        var asm = Assembly.GetExecutingAssembly();
        foreach (var name in asm.GetManifestResourceNames())
            if (name.StartsWith("lang.") && name.EndsWith(".lang"))
                using (var r = new StreamReader(asm.GetManifestResourceStream(name), Encoding.UTF8))
                    Read(name.Substring(5, name.Length - 10), r);
        foreach (var dir in new[] {
            Path.Combine(Application.StartupPath, "lang"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WheelLab", "lang") })
        {
            try
            {
                if (!Directory.Exists(dir)) continue;
                foreach (var f in Directory.GetFiles(dir, "*.lang"))
                    using (var r = new StreamReader(f, Encoding.UTF8)) Read(Path.GetFileNameWithoutExtension(f), r);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        all.TryGetValue("en", out english);
        Use(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
    }

    static void Read(string code, TextReader r)
    {
        Dictionary<string, string> d;
        if (!all.TryGetValue(code, out d)) all[code] = d = new Dictionary<string, string>();
        string line;
        while ((line = r.ReadLine()) != null)
        {
            line = line.Trim();
            int eq = line.IndexOf('=');
            if (line.Length == 0 || line[0] == '#' || eq < 1) continue;
            d[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim().Replace("\\n", "\n");
        }
    }

    public static void Use(string code)
    {
        if (!all.ContainsKey(code)) code = "en";
        all.TryGetValue(code, out current);
        Code = code;
    }

    // [kod, a nyelv sajat neve]
    public static List<KeyValuePair<string, string>> Languages()
    {
        var list = new List<KeyValuePair<string, string>>();
        foreach (var p in all)
        {
            string n;
            list.Add(new KeyValuePair<string, string>(p.Key, p.Value.TryGetValue("language.name", out n) ? n : p.Key));
        }
        list.Sort((a, b) => string.Compare(a.Value, b.Value, StringComparison.CurrentCulture));
        return list;
    }

    public static bool Has(string key)
    {
        return (current != null && current.ContainsKey(key)) || (english != null && english.ContainsKey(key));
    }

    public static string T(string key)
    {
        string s;
        if (current != null && current.TryGetValue(key, out s)) return s;
        if (english != null && english.TryGetValue(key, out s)) return s;
        return key;
    }

    public static string F(string key, params object[] args)
    {
        try { return string.Format(T(key), args); }
        catch (FormatException)   // hibas forditas: angol szoveg
        {
            string s;
            return english != null && english.TryGetValue(key, out s) ? string.Format(s, args) : key;
        }
    }
}
