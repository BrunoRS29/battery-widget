using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace BatteryWidget
{
    [StructLayout(LayoutKind.Sequential)]
    public struct DevPropKey
    {
        public Guid Fmtid;
        public uint Pid;
        public DevPropKey(string fmtid, uint pid) { Fmtid = new Guid(fmtid); Pid = pid; }
    }

    /// <summary>Leitura de dispositivos e propriedades do Plug and Play.</summary>
    public sealed class DevNode
    {
        [StructLayout(LayoutKind.Sequential)]
        struct SP_DEVINFO_DATA { public int cbSize; public Guid ClassGuid; public uint DevInst; public IntPtr Reserved; }

        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevs(IntPtr g, string enumerator, IntPtr w, int flags);
        [DllImport("setupapi.dll", SetLastError = true)] static extern bool SetupDiEnumDeviceInfo(IntPtr s, int i, ref SP_DEVINFO_DATA d);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr s);
        [DllImport("setupapi.dll", SetLastError = true, EntryPoint = "SetupDiGetDevicePropertyW")]
        static extern bool SetupDiGetDeviceProperty(IntPtr s, ref SP_DEVINFO_DATA d, ref DevPropKey key, out uint type, byte[] buf, int size, out int req, int flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_IDW(uint inst, StringBuilder buf, int len, int flags);
        [DllImport("cfgmgr32.dll")] static extern int CM_Get_Parent(out uint parent, uint inst, int flags);

        public string InstanceId;
        readonly Dictionary<DevPropKey, byte[]> values = new Dictionary<DevPropKey, byte[]>();

        public byte[] Get(DevPropKey key) { byte[] v; return values.TryGetValue(key, out v) ? v : null; }
        public string GetString(DevPropKey key)
        {
            byte[] v = Get(key);
            return v == null ? null : Encoding.Unicode.GetString(v).TrimEnd('\0');
        }

        /// <summary>Dispositivos presentes de um enumerador (ex.: BTHENUM), com as propriedades pedidas.</summary>
        public static List<DevNode> List(string enumerator, params DevPropKey[] keys)
        {
            var list = new List<DevNode>();
            IntPtr set = SetupDiGetClassDevs(IntPtr.Zero, enumerator, IntPtr.Zero, 0x6); // PRESENT | ALLCLASSES
            if (set == new IntPtr(-1)) return list;
            try
            {
                var d = new SP_DEVINFO_DATA();
                d.cbSize = Marshal.SizeOf(d);
                var buf = new byte[1024];
                for (int i = 0; SetupDiEnumDeviceInfo(set, i, ref d); i++)
                {
                    var node = new DevNode { InstanceId = IdOf(d.DevInst) };
                    foreach (DevPropKey k in keys)
                    {
                        DevPropKey key = k;
                        uint type; int req;
                        if (!SetupDiGetDeviceProperty(set, ref d, ref key, out type, buf, buf.Length, out req, 0) || type == 0) continue;
                        var v = new byte[req];
                        Array.Copy(buf, v, req);
                        node.values[k] = v;
                    }
                    list.Add(node);
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
            return list;
        }

        public static string IdOf(uint inst)
        {
            var sb = new StringBuilder(400);
            return CM_Get_Device_IDW(inst, sb, sb.Capacity, 0) == 0 ? sb.ToString() : "";
        }

        static readonly Regex BtAddress = new Regex(@"DEV_([0-9A-F]{12})|([0-9A-F]{12})_C[0-9A-F]{8}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static string BluetoothAddress(string instanceId)
        {
            Match m = BtAddress.Match(instanceId);
            return !m.Success ? null : (m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).ToUpperInvariant();
        }

        /// <summary>Id do aparelho fisico dono de uma colecao HID: "bt:ENDERECO" ou "usb:INSTANCIA".</summary>
        public static string PhysicalId(uint inst)
        {
            uint cur = inst;
            for (int depth = 0; depth < 8; depth++)
            {
                string id = IdOf(cur);
                if (id.StartsWith("BTH", StringComparison.OrdinalIgnoreCase))
                {
                    string addr = BluetoothAddress(id);
                    if (addr != null) return "bt:" + addr;
                }
                else if (!id.StartsWith("HID\\", StringComparison.OrdinalIgnoreCase) && id.IndexOf("&MI_", StringComparison.OrdinalIgnoreCase) < 0)
                    return "usb:" + id;
                if (CM_Get_Parent(out cur, cur, 0) != 0) break;
            }
            return "usb:" + IdOf(inst);
        }
    }
}
