using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Microsoft.Win32;

namespace BatteryWidget
{
    /// <summary>settings.ini: posicao, nomes trocados (name.ID) e aparelhos ocultos (hidden.ID). Usar so na thread da interface.</summary>
    public static class Settings
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunName = "BatteryWidget";

        static string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BatteryWidget");
        static SortedDictionary<string, string> values;

        public static string Folder
        {
            get { return folder; }
            set { folder = value; values = null; }
        }

        static string FilePath { get { return Path.Combine(folder, "settings.ini"); } }

        static SortedDictionary<string, string> Values
        {
            get
            {
                if (values != null) return values;
                values = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    if (File.Exists(FilePath))
                        foreach (string line in File.ReadAllLines(FilePath, Encoding.UTF8))
                        {
                            int eq = line.IndexOf('=');
                            if (eq > 0) values[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                        }
                }
                catch (IOException ex) { Log.Write("Ajustes", ex.Message); }
                catch (UnauthorizedAccessException ex) { Log.Write("Ajustes", ex.Message); }
                return values;
            }
        }

        static void Set(string key, string value)
        {
            if (string.IsNullOrEmpty(value)) Values.Remove(key);
            else Values[key] = value;
        }

        static void Save()
        {
            try
            {
                Directory.CreateDirectory(folder);
                var lines = new List<string>();
                foreach (KeyValuePair<string, string> p in Values) lines.Add(p.Key + "=" + p.Value);
                File.WriteAllLines(FilePath, lines, Encoding.UTF8);
            }
            catch (IOException ex) { Log.Write("Ajustes", ex.Message); }
            catch (UnauthorizedAccessException ex) { Log.Write("Ajustes", ex.Message); }
        }

        public static bool LoadPosition(out double left, out double top)
        {
            top = double.NaN;
            return Number("left", out left) && Number("top", out top);
        }

        static bool Number(string key, out double v)
        {
            string s;
            v = double.NaN;
            return Values.TryGetValue(key, out s) && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        }

        public static void SavePosition(double left, double top)
        {
            Set("left", left.ToString(CultureInfo.InvariantCulture));
            Set("top", top.ToString(CultureInfo.InvariantCulture));
            Save();
        }

        public static string CustomName(string id)
        {
            string s;
            return Values.TryGetValue("name." + id, out s) ? s : null;
        }

        /// <summary>Nome vazio volta ao nome original do aparelho.</summary>
        public static void Rename(string id, string name)
        {
            Set("name." + id, (name ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim());
            Save();
        }

        public static bool IsHidden(string id) { return Values.ContainsKey("hidden." + id); }

        public static void Hide(string id) { Set("hidden." + id, "1"); Save(); }

        static List<string> HiddenKeys()
        {
            var keys = new List<string>();
            foreach (string k in Values.Keys) if (k.StartsWith("hidden.", StringComparison.OrdinalIgnoreCase)) keys.Add(k);
            return keys;
        }

        public static bool AnyHidden { get { return HiddenKeys().Count > 0; } }

        public static void ShowAll()
        {
            foreach (string k in HiddenKeys()) Values.Remove(k);
            Save();
        }

        static string RunCommand
        {
            get { return "\"" + System.Reflection.Assembly.GetExecutingAssembly().Location + "\""; }
        }

        public static bool StartWithWindows
        {
            get
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
                    return k != null && string.Equals(k.GetValue(RunName) as string, RunCommand, StringComparison.OrdinalIgnoreCase);
            }
            set
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) k.SetValue(RunName, RunCommand);
                    else k.DeleteValue(RunName, false);
                }
            }
        }
    }
}
