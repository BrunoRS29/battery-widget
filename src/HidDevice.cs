using System;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace BatteryWidget
{
    /// <summary>Leitura e escrita com timeout em uma colecao HID.</summary>
    public sealed class HidDevice : IDisposable
    {
        [DllImport("hid.dll")] static extern bool HidD_FlushQueue(SafeFileHandle h);


        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern SafeFileHandle CreateFile(string n, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr t);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool WriteFile(SafeFileHandle h, IntPtr b, int n, IntPtr w, IntPtr o);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool ReadFile(SafeFileHandle h, IntPtr b, int n, IntPtr r, IntPtr o);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetOverlappedResult(SafeFileHandle h, IntPtr o, out int n, bool wait);
        [DllImport("kernel32.dll")] static extern bool CancelIoEx(SafeFileHandle h, IntPtr o);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateEvent(IntPtr a, bool manual, bool initial, string name);
        [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

        const uint GENERIC_READ_WRITE = 0xC0000000;
        const uint GENERIC_READ = 0x80000000;
        const uint FILE_SHARE_RW = 3, OPEN_EXISTING = 3, FILE_FLAG_OVERLAPPED = 0x40000000;
        const int ERROR_IO_PENDING = 997;

        readonly SafeFileHandle handle;


        HidDevice(SafeFileHandle h) { handle = h; }

        public static HidDevice Open(string path)
        {
            SafeFileHandle h = CreateFile(path, GENERIC_READ_WRITE, FILE_SHARE_RW, IntPtr.Zero, OPEN_EXISTING, FILE_FLAG_OVERLAPPED, IntPtr.Zero);
            if (h.IsInvalid) { h.Dispose(); return null; }
            return new HidDevice(h);
        }

        /// <summary>Sem acesso de escrita: para colecoes que so enviam dados.</summary>
        public static HidDevice OpenReadOnly(string path)
        {
            SafeFileHandle h = CreateFile(path, GENERIC_READ, FILE_SHARE_RW, IntPtr.Zero, OPEN_EXISTING, FILE_FLAG_OVERLAPPED, IntPtr.Zero);
            if (h.IsInvalid) { h.Dispose(); return null; }
            return new HidDevice(h);
        }

        public void Flush() { HidD_FlushQueue(handle); }

        public bool Write(byte[] data, int timeoutMs)
        {
            return Transfer(data, true, timeoutMs) == data.Length;
        }

        /// <summary>Bytes lidos, 0 no timeout, -1 em erro.</summary>
        public int Read(byte[] data, int timeoutMs)
        {
            return Transfer(data, false, timeoutMs);
        }

        // Os buffers ficam em memoria nao gerenciada: o kernel os usa depois que a chamada retorna.
        int Transfer(byte[] data, bool write, int timeoutMs)
        {
            IntPtr ev = CreateEvent(IntPtr.Zero, true, false, null);
            IntPtr buf = Marshal.AllocHGlobal(data.Length);
            IntPtr ov = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(NativeOverlapped)));
            try
            {
                var o = new NativeOverlapped();
                o.EventHandle = ev;
                Marshal.StructureToPtr(o, ov, false);
                if (write) Marshal.Copy(data, 0, buf, data.Length);
                bool done = write
                    ? WriteFile(handle, buf, data.Length, IntPtr.Zero, ov)
                    : ReadFile(handle, buf, data.Length, IntPtr.Zero, ov);
                int n;
                if (!done)
                {
                    if (Marshal.GetLastWin32Error() != ERROR_IO_PENDING) return -1;
                    if (WaitForSingleObject(ev, (uint)timeoutMs) != 0)
                    {
                        CancelIoEx(handle, ov);
                        GetOverlappedResult(handle, ov, out n, true);
                        return 0;
                    }
                }
                if (!GetOverlappedResult(handle, ov, out n, true)) return -1;
                if (!write) Marshal.Copy(buf, data, 0, n);
                return n;
            }
            finally
            {
                Marshal.FreeHGlobal(ov);
                Marshal.FreeHGlobal(buf);
                CloseHandle(ev);
            }
        }

        public void Dispose() { handle.Dispose(); }
    }
}
