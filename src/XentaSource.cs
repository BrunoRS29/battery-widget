using System;
using System.Collections.Generic;

namespace BatteryWidget
{
    /// <summary>
    /// Mouses com receptor Xenta (VID 1D57). O receptor envia sozinho, a cada ~2 s, o quadro
    /// [03][modelo][40|41][estado][nivel]; estado 1 = na bateria, 2 = cheia, 3 = carregando.
    /// Nada e enviado: a colecao e aberta so para leitura e fica aberta entre as leituras.
    /// </summary>
    public sealed class XentaSource : IBatterySource
    {
        sealed class Listener
        {
            public HidDevice Device;
            public byte[] Last, Previous;
            public DateTime LastAt;
        }

        // So inclua aqui um receptor depois de confirmar que ele envia estes quadros.
        static readonly int[] Receivers = { 0xFA65 };
        const int Vid = 0x1D57, FrameLength = 5, FirstListenMs = 5000, DrainMs = 30, StaleSeconds = 15;

        readonly Dictionary<string, Listener> listeners = new Dictionary<string, Listener>(StringComparer.OrdinalIgnoreCase);

        public string Name { get { return "Xenta"; } }

        public List<DeviceInfo> Read(ScanContext context)
        {
            var list = new List<DeviceInfo>();
            var present = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (HidNode n in context.Hid)
            {
                if (n.Vid != Vid || Array.IndexOf(Receivers, n.Pid) < 0) continue;
                if (n.UsagePage != 0x000A || n.InputLength != FrameLength || n.OutputLength != 0) continue;
                present.Add(n.Path);
                Listener l;
                bool fresh = !listeners.TryGetValue(n.Path, out l);
                if (fresh)
                {
                    HidDevice d = HidDevice.OpenReadOnly(n.Path);
                    if (d == null) continue;
                    l = new Listener { Device = d };
                    listeners[n.Path] = l;
                }
                if (!Drain(l, fresh)) { l.Device.Dispose(); listeners.Remove(n.Path); continue; }
                list.Add(Describe(n, l));
            }
            foreach (string path in new List<string>(listeners.Keys))
                if (!present.Contains(path)) { listeners[path].Device.Dispose(); listeners.Remove(path); }
            return list;
        }

        /// <summary>Le os quadros acumulados. Na primeira vez espera ate dois quadros. False se o aparelho saiu.</summary>
        static bool Drain(Listener l, bool fresh)
        {
            DateTime end = DateTime.UtcNow.AddMilliseconds(FirstListenMs);
            int got = 0;
            while (true)
            {
                int wait = DrainMs;
                if (fresh && got < 2)
                {
                    wait = (int)(end - DateTime.UtcNow).TotalMilliseconds;
                    if (wait <= 0) return true;
                }
                var r = new byte[FrameLength];
                int n = l.Device.Read(r, wait);
                if (n < 0) return false;
                if (n == 0) return true;
                if (n < FrameLength || r[0] != 0x03 || (r[2] != 0x40 && r[2] != 0x41)) continue;
                l.Previous = l.Last;
                l.Last = r;
                l.LastAt = DateTime.UtcNow;
                got++;
            }
        }

        static DeviceInfo Describe(HidNode n, Listener l)
        {
            var d = new DeviceInfo
            {
                Id = n.PhysicalId, Name = l.Last != null ? ModelName(l.Last[1]) : "Mouse sem fio", Kind = DeviceKind.Mouse,
                Online = false, Status = "dormindo", Detail = "Dormindo ou desligado"
            };
            if (l.Last == null || (DateTime.UtcNow - l.LastAt).TotalSeconds > StaleSeconds) return d;
            byte state = l.Last[3], level = l.Last[4];
            // Ao conectar, o primeiro quadro pode trazer um falso 100%: na bateria, so vale quando dois concordam.
            bool agreed = l.Previous != null && l.Previous[3] == state && l.Previous[4] == level;
            if (state == 2) { d.Level = 100; d.Detail = "Bateria cheia"; }
            else if (state == 3) { d.Charging = true; if (level >= 1 && level <= 100) d.Level = level; d.Detail = "Carregando"; }
            else if (state == 1 && agreed && level >= 1 && level <= 100) { d.Level = level; d.Detail = "Conex\u00E3o sem fio 2.4G"; }
            else return d;
            d.Online = true;
            d.Status = "";
            return d;
        }

        static string ModelName(byte code)
        {
            switch (code)
            {
                case 0x30: case 0x3D: case 0x50: return "M900 Pro"; // Delux
                default: return "Mouse sem fio";
            }
        }
    }
}
