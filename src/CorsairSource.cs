using System;
using System.Collections.Generic;

namespace BatteryWidget
{
    /// <summary>Headsets Corsair sem fio: pergunta ao headset, pelo dongle, o nivel e o estado de carga. So consultas GET.</summary>
    public sealed class CorsairBragiSource : IBatterySource
    {
        struct Dongle { public int Vid, Pid; public string Fallback; }

        // So inclua aqui um dongle depois de confirmar que ele usa este protocolo.
        static readonly Dongle[] Known = { new Dongle { Vid = 0x1B1C, Pid = 0x0A42, Fallback = "Virtuoso" } };

        const int ReportLength = 64, TimeoutMs = 500;
        const byte RequestReport = 0x02, ReplyReport = 0x01;
        const byte Headset = 0x09, FromHeadset = 0x01, Get = 0x02, StatusOk = 0x00;
        const byte LevelProperty = 0x0F, ChargeProperty = 0x10;
        const int ChargingState = 1;

        public string Name { get { return "Corsair"; } }

        public List<DeviceInfo> Read(ScanContext context)
        {
            var list = new List<DeviceInfo>();
            foreach (HidNode n in context.Hid)
            {
                if (n.UsagePage != 0xFF42 || n.Usage != 0x0001 || n.InputLength != ReportLength || n.OutputLength != ReportLength) continue;
                foreach (Dongle k in Known)
                    if (k.Vid == n.Vid && k.Pid == n.Pid) list.Add(ReadHeadset(n, k.Fallback));
            }
            return list;
        }

        static DeviceInfo ReadHeadset(HidNode node, string fallback)
        {
            var d = new DeviceInfo
            {
                Id = node.PhysicalId, Name = ShortName(node.Product, fallback), Kind = DeviceKind.Headset,
                Online = false, Status = "dormindo", Detail = "Dormindo ou desligado"
            };
            using (HidDevice h = HidDevice.Open(node.Path))
            {
                if (h == null) return d;
                int? tenths = Query(h, LevelProperty) ?? Query(h, LevelProperty);
                if (!tenths.HasValue || tenths < 0 || tenths > 1000) return d; // em decimos de %
                d.Level = tenths.Value / 10;
                d.Charging = Query(h, ChargeProperty) == ChargingState;
            }
            d.Online = true;
            d.Status = "";
            d.Detail = "Conex\u00E3o sem fio pelo dongle";
            return d;
        }

        /// <summary>O nome com a marca nao cabe na linha do widget.</summary>
        public static string ShortName(string product, string fallback)
        {
            const string brand = "CORSAIR ";
            string s = Naming.Clean(product, fallback);
            return s.StartsWith(brand, StringComparison.OrdinalIgnoreCase) ? s.Substring(brand.Length).Trim() : s;
        }

        static int? Query(HidDevice d, byte property)
        {
            var req = new byte[ReportLength];
            req[0] = RequestReport; req[1] = Headset; req[2] = Get; req[3] = property;

            d.Flush();
            if (d.Write(req, TimeoutMs))
            {
                DateTime end = DateTime.UtcNow.AddMilliseconds(TimeoutMs);
                while (true)
                {
                    int left = (int)(end - DateTime.UtcNow).TotalMilliseconds;
                    if (left <= 0) break;
                    var r = new byte[ReportLength];
                    if (d.Read(r, left) < 0) break;
                    // O canal tambem traz avisos de volume e do proprio dongle: ignora.
                    if (r[0] != ReplyReport || r[1] != FromHeadset || r[2] != Get) continue;
                    return r[3] == StatusOk ? (int?)BitConverter.ToInt32(r, 4) : null;
                }
            }
            return null;
        }
    }
}
