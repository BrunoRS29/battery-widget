using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace BatteryWidget
{
    /// <summary>Teclados com dongle SONiX que respondem a GET_DEVICE_INFO (AA 10). Unica fonte que escreve no aparelho.</summary>
    public sealed class AulaSonixSource : IBatterySource
    {
        struct Dongle { public int Vid, Pid; public string Fallback; }

        // So inclua aqui um dongle depois de confirmar que ele usa este protocolo.
        static readonly Dongle[] Known = { new Dongle { Vid = 0x0C45, Pid = 0xFEFE, Fallback = "Teclado Aula" } };

        const int ReportLength = 33, ChunkLength = 24, TimeoutMs = 800;

        public string Name { get { return "Aula/SONiX"; } }

        public List<DeviceInfo> Read(ScanContext context)
        {
            var list = new List<DeviceInfo>();
            foreach (HidNode n in context.Hid)
            {
                if (n.UsagePage != 0xFF60 || n.Usage != 0x0061 || n.InputLength != ReportLength || n.OutputLength != ReportLength) continue;
                foreach (Dongle k in Known)
                    if (k.Vid == n.Vid && k.Pid == n.Pid) list.Add(ReadKeyboard(n, k.Fallback));
            }
            return list;
        }

        static DeviceInfo ReadKeyboard(HidNode node, string fallback)
        {
            var d = new DeviceInfo
            {
                Id = node.PhysicalId, Name = Naming.Clean(node.Product, fallback), Kind = DeviceKind.Keyboard,
                Online = false, Status = "dormindo", Detail = "Dormindo ou desligado"
            };
            byte[] info = null;
            using (HidDevice h = HidDevice.Open(node.Path))
                if (h != null) info = ReadInfo(h);
            if (info == null || info[17] < 1 || info[17] > 100) return d;
            d.Online = true;
            d.Status = "";
            d.Level = info[17];
            d.Charging = info[18] != 0;
            d.Detail = info[16] == 2 ? "Conex\u00E3o sem fio 2.4G" : "Conectado";
            return d;
        }

        static byte[] ReadInfo(HidDevice d)
        {
            var info = new byte[ChunkLength * 2];
            for (int part = 0; part < 2; part++)
            {
                int addr = part * ChunkLength;
                byte[] r = Query(d, addr, part == 1) ?? Query(d, addr, part == 1);
                if (r == null) return null;
                Array.Copy(r, 9, info, addr, ChunkLength);
            }
            return info;
        }

        static byte[] Query(HidDevice d, int addr, bool last)
        {
            var req = new byte[ReportLength];
            req[1] = 0xAA; req[2] = 0x10; req[3] = ChunkLength;
            req[4] = (byte)(addr & 0xFF); req[5] = (byte)(addr >> 8);
            req[7] = (byte)(last ? 1 : 0);

            d.Flush();
            if (!d.Write(req, TimeoutMs)) return null;
            DateTime end = DateTime.UtcNow.AddMilliseconds(TimeoutMs);
            while (true)
            {
                int left = (int)(end - DateTime.UtcNow).TotalMilliseconds;
                if (left <= 0) return null;
                var r = new byte[ReportLength];
                int n = d.Read(r, left);
                if (n < 0) return null;
                if (n == ReportLength && r[1] == 0x55 && r[2] == 0x10 && r[3] == ChunkLength && r[4] == req[4] && r[5] == req[5])
                    return r;
            }
        }
    }

    /// <summary>Headset Redragon H510-PRO (040B:0897): o dongle nao informa bateria, so da para ver a presenca.</summary>
    public sealed class WeltrendHeadsetSource : IBatterySource
    {
        public string Name { get { return "Headset H510"; } }

        public List<DeviceInfo> Read(ScanContext context)
        {
            DeviceInfo d = null;
            foreach (HidNode n in context.Hid)
            {
                if (n.Vid != 0x040B || n.Pid != 0x0897) continue;
                if (d == null)
                    d = new DeviceInfo
                    {
                        Id = "usb:040B:0897", Kind = DeviceKind.Headset, Name = Naming.Clean(n.Product, "Headset"),
                        Status = "dongle", Detail = "Dongle conectado\nO dongle n\u00E3o informa o n\u00EDvel da bateria"
                    };
                // Pelo cabo, o headset aparece com o mesmo VID/PID; so o nome muda.
                if (n.Product.IndexOf("USB Gaming Headset", StringComparison.OrdinalIgnoreCase) < 0) continue;
                d.Charging = true;
                d.Status = "cabo";
                d.Detail = "Ligado ao PC pelo cabo, carregando\nO n\u00EDvel da bateria n\u00E3o \u00E9 informado";
            }
            var list = new List<DeviceInfo>();
            if (d != null) list.Add(d);
            return list;
        }
    }

    /// <summary>Bluetooth classico e LE: usa o nivel de bateria que o proprio Windows publica.</summary>
    public sealed class BluetoothSource : IBatterySource
    {
        static readonly DevPropKey NameKey = new DevPropKey("B725F130-47EF-101A-A5F1-02608C9EEBAC", 10);
        static readonly DevPropKey BatteryKey = new DevPropKey("104EA319-6EE2-4701-BD47-8DDBF425BBE5", 2);
        static readonly DevPropKey ConnectedKey = new DevPropKey("83DA6326-97A6-4088-9453-A1923F573B29", 15);
        static readonly DevPropKey ClassKey = new DevPropKey("2BD67D8B-8BEB-48D5-87E0-6CDA3428040A", 10);

        public string Name { get { return "Bluetooth"; } }

        public List<DeviceInfo> Read(ScanContext context) { return Read(context, false); }

        public List<DeviceInfo> Read(ScanContext context, bool includeDisconnected)
        {
            var nodes = DevNode.List("BTHENUM", NameKey, BatteryKey, ConnectedKey, ClassKey);
            nodes.AddRange(DevNode.List("BTHLE", NameKey, BatteryKey, ConnectedKey, ClassKey));

            // O nivel pode estar no aparelho ou em um dos servicos dele (ex.: Hands-Free).
            var levels = new Dictionary<string, int>();
            foreach (DevNode n in nodes)
            {
                string addr = DevNode.BluetoothAddress(n.InstanceId);
                byte[] b = n.Get(BatteryKey);
                if (addr != null && b != null && b.Length > 0 && b[0] <= 100) levels[addr] = b[0];
            }

            var found = new Dictionary<string, DeviceInfo>();
            foreach (DevNode n in nodes)
            {
                if (n.InstanceId.IndexOf("\\DEV_", StringComparison.OrdinalIgnoreCase) < 0) continue;
                string addr = DevNode.BluetoothAddress(n.InstanceId);
                byte[] on = n.Get(ConnectedKey);
                bool connected = on != null && on.Length > 0 && on[0] != 0;
                if (addr == null || (!connected && !includeDisconnected)) continue;
                byte[] cod = n.Get(ClassKey);
                uint cls = cod != null && cod.Length >= 4 ? BitConverter.ToUInt32(cod, 0) : 0;
                uint major = (cls >> 8) & 0x1F;
                if (major == 1 || major == 2) continue; // computador ou celular: nao e periferico
                string name = (n.GetString(NameKey) ?? "").Trim();
                int level;
                var d = new DeviceInfo
                {
                    Id = "bt:" + addr, Name = name.Length > 0 ? name : "Bluetooth", Online = connected,
                    Kind = KindOf(cls, name, "bt:" + addr, context), Detail = "Bluetooth"
                };
                if (levels.TryGetValue(addr, out level)) d.Level = level;
                else d.Detail += "\nO aparelho n\u00E3o informa a bateria ao Windows";
                found[addr] = d;
            }
            return new List<DeviceInfo>(found.Values);
        }

        static DeviceKind KindOf(uint cls, string name, string id, ScanContext context)
        {
            DeviceKind? byName = Naming.KindFromName(name);
            return KindFromClass(cls, byName) ?? GenericHidBatterySource.KindFromUsages(context.Hid, id) ?? byName ?? DeviceKind.Other;
        }

        public static DeviceKind? KindFromClass(uint cls, DeviceKind? byName)
        {
            uint major = (cls >> 8) & 0x1F, minor = (cls >> 2) & 0x3F;
            if (major == 4)
            {
                if (byName == DeviceKind.Earbuds) return byName; // a classe nao separa fone intra-auricular
                if (minor == 1 || minor == 2 || minor == 6) return DeviceKind.Headset;
                if (minor == 5 || minor == 7 || minor == 10) return DeviceKind.Speaker;
            }
            if (major == 5)
            {
                uint low = minor & 0xF;
                if (low == 1 || low == 2) return DeviceKind.Gamepad;
                if ((minor & 0x10) != 0) return DeviceKind.Keyboard;
                if ((minor & 0x20) != 0) return DeviceKind.Mouse;
            }
            return null;
        }
    }

    /// <summary>Aparelhos que declaram a bateria no padrao HID. So leituras, e so nos campos declarados.</summary>
    public sealed class GenericHidBatterySource : IBatterySource
    {
        public string Name { get { return "HID padr\u00E3o"; } }

        public List<DeviceInfo> Read(ScanContext context)
        {
            var found = new Dictionary<string, DeviceInfo>();
            foreach (HidNode n in context.Hid)
            {
                if (n.UsagePage == 0x84 || n.UsagePage == 0x0D) continue; // no-break; canetas e telas de toque
                foreach (HidBatteryField f in n.Battery)
                {
                    if (found.ContainsKey(n.PhysicalId)) break;
                    bool charging;
                    int? level = HidCatalog.ReadLevel(n, f, out charging);
                    if (!level.HasValue) continue;
                    string name = Naming.Clean(n.Product, "Aparelho sem fio");
                    found[n.PhysicalId] = new DeviceInfo
                    {
                        Id = n.PhysicalId, Name = name, Level = level, Charging = charging, Detail = "Bateria no padr\u00E3o HID",
                        Kind = Own(n) ?? KindFromUsages(context.Hid, n.PhysicalId) ?? Naming.KindFromName(n.Product) ?? DeviceKind.Other
                    };
                }
            }
            return new List<DeviceInfo>(found.Values);
        }

        static DeviceKind? Own(HidNode n)
        {
            if (n.UsagePage != 1) return null;
            return n.Usage == 6 ? DeviceKind.Keyboard : n.Usage == 2 ? DeviceKind.Mouse
                : n.Usage == 4 || n.Usage == 5 ? (DeviceKind?)DeviceKind.Gamepad : null;
        }

        /// <summary>Tipo pela primeira interface: mouses e teclados costumam expor os dois usos, e a principal vem antes.</summary>
        public static DeviceKind? KindFromUsages(List<HidNode> nodes, string physicalId)
        {
            bool media = false;
            foreach (HidNode n in nodes)
            {
                if (n.PhysicalId != physicalId) continue;
                DeviceKind? k = Own(n);
                if (k.HasValue) return k;
                if (n.UsagePage == 0x0B || n.UsagePage == 0x0C) media = true;
            }
            return media ? (DeviceKind?)DeviceKind.Headset : null;
        }
    }

    /// <summary>Controles de Xbox sem fio. O XInput so informa quatro niveis.</summary>
    public sealed class XInputSource : IBatterySource
    {
        [StructLayout(LayoutKind.Sequential)]
        struct BATTERY { public byte Type, Level; }
        [DllImport("xinput1_4.dll")] static extern int XInputGetBatteryInformation(int user, byte devType, out BATTERY b);

        static readonly int[] Percent = { 5, 25, 60, 100 };
        static readonly string[] Text = { "vazia", "baixa", "m\u00E9dia", "cheia" };

        public string Name { get { return "Xbox"; } }

        public List<DeviceInfo> Read(ScanContext context)
        {
            var list = new List<DeviceInfo>();
            for (int i = 0; i < 4; i++)
            {
                BATTERY b;
                if (XInputGetBatteryInformation(i, 0, out b) != 0) continue;
                if ((b.Type != 2 && b.Type != 3) || b.Level > 3) continue; // ausente, com fio ou desconhecido
                list.Add(new DeviceInfo
                {
                    Id = "xinput:" + i, Name = "Controle Xbox" + (i > 0 ? " " + (i + 1) : ""), Kind = DeviceKind.Gamepad,
                    Level = Percent[b.Level], LevelText = Text[b.Level], Detail = "N\u00EDvel aproximado"
                });
            }
            return list;
        }
    }
}
