using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace BatteryWidget
{
    /// <summary>Campo de bateria declarado no descritor HID.</summary>
    public sealed class HidBatteryField
    {
        public int ReportType;  // 0 = input, 2 = feature
        public byte ReportId;
        public ushort Page, Usage, LinkCollection;
        public int Min, Max, Bits;
    }

    /// <summary>Uma colecao HID presente (so metadados).</summary>
    public sealed class HidNode
    {
        public string Path, PhysicalId, Product = "";
        public int Vid, Pid, UsagePage, Usage, InputLength, OutputLength, FeatureLength;
        public List<HidBatteryField> Battery = new List<HidBatteryField>();
    }

    /// <summary>Enumera colecoes HID. Abre sem acesso de leitura/escrita; nenhuma escrita acontece aqui.</summary>
    public static class HidCatalog
    {
        [StructLayout(LayoutKind.Sequential)]
        struct IFDATA { public int cbSize; public Guid g; public int Flags; public IntPtr Reserved; }
        [StructLayout(LayoutKind.Sequential)]
        struct SP_DEVINFO_DATA { public int cbSize; public Guid ClassGuid; public uint DevInst; public IntPtr Reserved; }
        [StructLayout(LayoutKind.Sequential)]
        struct HIDD_ATTRIBUTES { public int Size; public ushort Vid, Pid, Version; }
        [StructLayout(LayoutKind.Sequential)]
        struct HIDP_CAPS
        {
            public ushort Usage, UsagePage, InLen, OutLen, FeatLen;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public ushort[] Reserved;
            public ushort Nodes, InBtn, InVal, InIdx, OutBtn, OutVal, OutIdx, FeatBtn, FeatVal, FeatIdx;
        }

        const int HIDP_STATUS_SUCCESS = 0x00110000;

        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
        [DllImport("hid.dll")] static extern bool HidD_GetAttributes(SafeFileHandle h, ref HIDD_ATTRIBUTES a);
        [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr p);
        [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr p);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr p, ref HIDP_CAPS caps);
        [DllImport("hid.dll")] static extern int HidP_GetValueCaps(int type, IntPtr buf, ref ushort n, IntPtr p);
        [DllImport("hid.dll")] static extern int HidP_GetUsageValue(int type, ushort page, ushort link, ushort usage, out uint value, IntPtr p, byte[] report, uint len);
        [DllImport("hid.dll")] static extern int HidP_GetUsages(int type, ushort page, ushort link, [Out] ushort[] usages, ref uint n, IntPtr p, byte[] report, uint len);
        [DllImport("hid.dll", SetLastError = true)] static extern bool HidD_GetFeature(SafeFileHandle h, byte[] b, int len);
        [DllImport("hid.dll", SetLastError = true)] static extern bool HidD_GetInputReport(SafeFileHandle h, byte[] b, int len);
        [DllImport("hid.dll", CharSet = CharSet.Unicode)] static extern bool HidD_GetProductString(SafeFileHandle h, StringBuilder b, int len);
        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr e, IntPtr w, int flags);
        [DllImport("setupapi.dll", SetLastError = true)] static extern bool SetupDiEnumDeviceInterfaces(IntPtr s, IntPtr d, ref Guid g, int i, ref IFDATA data);
        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr s, ref IFDATA data, IntPtr detail, int size, out int req, ref SP_DEVINFO_DATA info);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr s);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern SafeFileHandle CreateFile(string n, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr t);

        // O descritor nao muda enquanto o aparelho esta presente, entao so colecoes novas sao abertas.
        static readonly object gate = new object();
        static Dictionary<string, HidNode> cache = new Dictionary<string, HidNode>(StringComparer.OrdinalIgnoreCase);

        public static List<HidNode> Scan()
        {
            lock (gate)
            {
                var next = new Dictionary<string, HidNode>(StringComparer.OrdinalIgnoreCase);
                Guid g; HidD_GetHidGuid(out g);
                IntPtr set = SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, 0x12);
                if (set == new IntPtr(-1)) return new List<HidNode>();
                try
                {
                    var data = new IFDATA();
                    data.cbSize = Marshal.SizeOf(data);
                    for (int i = 0; SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref data); i++)
                    {
                        var info = new SP_DEVINFO_DATA();
                        info.cbSize = Marshal.SizeOf(info);
                        int req;
                        SetupDiGetDeviceInterfaceDetail(set, ref data, IntPtr.Zero, 0, out req, ref info);
                        if (req <= 0) continue;
                        IntPtr buf = Marshal.AllocHGlobal(req);
                        try
                        {
                            Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                            if (!SetupDiGetDeviceInterfaceDetail(set, ref data, buf, req, out req, ref info)) continue;
                            string path = Marshal.PtrToStringUni(new IntPtr(buf.ToInt64() + 4));
                            HidNode node;
                            if (!cache.TryGetValue(path, out node)) node = Describe(path, info.DevInst);
                            if (node != null) next[path] = node;
                        }
                        finally { Marshal.FreeHGlobal(buf); }
                    }
                }
                finally { SetupDiDestroyDeviceInfoList(set); }
                cache = next;
                var list = new List<HidNode>(next.Values);
                list.Sort(delegate(HidNode a, HidNode b) { return string.CompareOrdinal(a.Path, b.Path); });
                return list;
            }
        }

        static SafeFileHandle OpenMetadata(string path)
        {
            return CreateFile(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
        }

        static HidNode Describe(string path, uint devInst)
        {
            using (SafeFileHandle h = OpenMetadata(path))
            {
                IntPtr pre;
                if (h.IsInvalid || !HidD_GetPreparsedData(h, out pre)) return null;
                try
                {
                    var caps = new HIDP_CAPS();
                    if (HidP_GetCaps(pre, ref caps) != HIDP_STATUS_SUCCESS) return null;
                    var a = new HIDD_ATTRIBUTES();
                    a.Size = Marshal.SizeOf(a);
                    HidD_GetAttributes(h, ref a);
                    var node = new HidNode
                    {
                        Path = path, PhysicalId = DevNode.PhysicalId(devInst), Vid = a.Vid, Pid = a.Pid,
                        UsagePage = caps.UsagePage, Usage = caps.Usage,
                        InputLength = caps.InLen, OutputLength = caps.OutLen, FeatureLength = caps.FeatLen
                    };
                    var name = new StringBuilder(256);
                    if (HidD_GetProductString(h, name, 512)) node.Product = name.ToString();
                    AddBatteryFields(node, 2, caps.FeatVal, pre);
                    AddBatteryFields(node, 0, caps.InVal, pre);
                    return node;
                }
                finally { HidD_FreePreparsedData(pre); }
            }
        }

        static void AddBatteryFields(HidNode node, int type, ushort count, IntPtr pre)
        {
            if (count == 0) return;
            const int size = 72; // sizeof(HIDP_VALUE_CAPS)
            IntPtr buf = Marshal.AllocHGlobal(size * count);
            try
            {
                if (HidP_GetValueCaps(type, buf, ref count, pre) != HIDP_STATUS_SUCCESS) return;
                var c = new byte[size];
                for (int i = 0; i < count; i++)
                {
                    Marshal.Copy(new IntPtr(buf.ToInt64() + i * size), c, 0, size);
                    ushort page = BitConverter.ToUInt16(c, 0);
                    ushort first = BitConverter.ToUInt16(c, 56);
                    ushort last = c[12] != 0 ? BitConverter.ToUInt16(c, 58) : first;
                    for (int u = first; u <= last; u++)
                    {
                        if (!IsBatteryLevel(page, u)) continue;
                        node.Battery.Add(new HidBatteryField
                        {
                            ReportType = type, ReportId = c[2], Page = page, Usage = (ushort)u,
                            LinkCollection = BitConverter.ToUInt16(c, 6), Bits = BitConverter.ToUInt16(c, 18),
                            Min = BitConverter.ToInt32(c, 40), Max = BitConverter.ToInt32(c, 44)
                        });
                    }
                }
            }
            finally { Marshal.FreeHGlobal(buf); }
        }

        static bool IsBatteryLevel(int page, int usage)
        {
            // 06/20 Battery Strength; 85/64 e 85/65 estado de carga em %, 85/66 capacidade restante
            return (page == 0x06 && usage == 0x20) || (page == 0x85 && usage >= 0x64 && usage <= 0x66);
        }

        /// <summary>Le um campo de bateria (GET_REPORT, so leitura). Null se nao houver valor plausivel.</summary>
        public static int? ReadLevel(HidNode node, HidBatteryField f, out bool charging)
        {
            charging = false;
            using (SafeFileHandle h = OpenMetadata(node.Path))
            {
                IntPtr pre;
                if (h.IsInvalid || !HidD_GetPreparsedData(h, out pre)) return null;
                try
                {
                    var r = new byte[f.ReportType == 2 ? node.FeatureLength : node.InputLength];
                    if (r.Length == 0) return null;
                    r[0] = f.ReportId;
                    bool ok = f.ReportType == 2 ? HidD_GetFeature(h, r, r.Length) : HidD_GetInputReport(h, r, r.Length);
                    uint v;
                    if (!ok || HidP_GetUsageValue(f.ReportType, f.Page, f.LinkCollection, f.Usage, out v, pre, r, (uint)r.Length) != HIDP_STATUS_SUCCESS) return null;
                    if (f.Page == 0x85)
                    {
                        var on = new ushort[64];
                        uint n = (uint)on.Length;
                        if (HidP_GetUsages(f.ReportType, 0x85, 0, on, ref n, pre, r, (uint)r.Length) == HIDP_STATUS_SUCCESS)
                            charging = Array.IndexOf(on, (ushort)0x44, 0, (int)n) >= 0;
                    }
                    return ToPercent(v, f);
                }
                finally { HidD_FreePreparsedData(pre); }
            }
        }

        public static int? ToPercent(uint raw, HidBatteryField f)
        {
            long min = f.Min, max = f.Max;
            if (max <= min && f.Bits > 0 && f.Bits < 32) { min = 0; max = (1L << f.Bits) - 1; } // 0..255 declarado como -1
            double p = f.Page == 0x06 && max != 100 && max > min ? 100.0 * (raw - min) / (max - min) : raw;
            int level = (int)Math.Round(p);
            return level >= 1 && level <= 100 ? (int?)level : null;
        }
    }
}
