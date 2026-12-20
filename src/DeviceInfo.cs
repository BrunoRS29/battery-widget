using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;

namespace BatteryWidget
{
    // A ordem define a ordem das linhas no widget.
    public enum DeviceKind { Keyboard, Mouse, Headset, Earbuds, Speaker, Gamepad, Other }

    public sealed class DeviceInfo
    {
        public string Id;               // estavel entre leituras; chave de nome e ocultar em settings.ini
        public string Name;
        public DeviceKind Kind;
        public int? Level;              // 0 a 100; null quando o aparelho nao informa
        public string LevelText;        // usado quando so ha niveis aproximados (Xbox)
        public bool Charging;
        public bool Online = true;      // false = presente, mas dormindo ou desligado
        public string Status = "";      // texto curto ao lado do valor
        public string Detail = "";      // texto da dica
    }

    /// <summary>Dados compartilhados pelas fontes em uma mesma leitura.</summary>
    public sealed class ScanContext
    {
        readonly Lazy<List<HidNode>> hid = new Lazy<List<HidNode>>(HidCatalog.Scan, LazyThreadSafetyMode.ExecutionAndPublication);
        public List<HidNode> Hid { get { return hid.Value; } }
    }

    public interface IBatterySource
    {
        string Name { get; }
        List<DeviceInfo> Read(ScanContext context);
    }

    public static class Naming
    {
        static readonly Regex Suffix = new Regex(
            @"[\s\-_]*\b(dongle|receiver|2\.4\s?g(hz)?|wireless (gaming )?headset|usb gaming headset)\s*$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>Tira do nome USB o que descreve o dongle, e nao o aparelho.</summary>
        public static string Clean(string product, string fallback)
        {
            string s = (product ?? "").Trim('\0', ' ', '\t');
            string before;
            do { before = s; s = Suffix.Replace(s, "").Trim(); } while (s != before);
            return s.Length > 0 ? s : fallback;
        }

        public static DeviceKind? KindFromName(string name)
        {
            string n = (name ?? "").ToLowerInvariant();
            if (Has(n, "buds", "airpods", "earbud", "earphone", "tws")) return DeviceKind.Earbuds;
            if (Has(n, "headset", "headphone", "fone")) return DeviceKind.Headset;
            if (Has(n, "keyboard", "teclado")) return DeviceKind.Keyboard;
            if (Has(n, "mouse", "trackball")) return DeviceKind.Mouse;
            if (Has(n, "controller", "gamepad", "joystick", "controle", "dualsense", "dualshock")) return DeviceKind.Gamepad;
            if (Has(n, "speaker", "soundbar", "caixa de som")) return DeviceKind.Speaker;
            return null;
        }

        static bool Has(string n, params string[] words)
        {
            foreach (string w in words) if (n.Contains(w)) return true;
            return false;
        }
    }
}
