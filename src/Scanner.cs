using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;

namespace BatteryWidget
{
    /// <summary>Roda as fontes em paralelo. Uma fonte lenta ou com erro nao segura as outras.</summary>
    public sealed class Scanner
    {
        sealed class Runner
        {
            public IBatterySource Source;
            public Thread Thread;
            public volatile List<DeviceInfo> Last = new List<DeviceInfo>();
        }

        readonly int timeoutMs;
        readonly List<Runner> runners = new List<Runner>();

        public Scanner(int timeoutMs, params IBatterySource[] sources)
        {
            this.timeoutMs = timeoutMs;
            foreach (IBatterySource s in sources) runners.Add(new Runner { Source = s });
        }

        public List<DeviceInfo> Scan()
        {
            var context = new ScanContext();
            foreach (Runner item in runners)
            {
                Runner r = item;
                if (r.Thread != null && r.Thread.IsAlive) continue; // ainda presa na leitura anterior
                r.Thread = new Thread(delegate()
                {
                    try { r.Last = r.Source.Read(context); }
                    catch (Exception ex) { r.Last = new List<DeviceInfo>(); Log.Write(r.Source.Name, ex.GetType().Name + ": " + ex.Message); }
                }) { IsBackground = true, Name = r.Source.Name };
                r.Thread.Start();
            }
            Stopwatch clock = Stopwatch.StartNew();
            var lists = new List<List<DeviceInfo>>();
            foreach (Runner r in runners)
            {
                int left = Math.Max(0, timeoutMs - (int)clock.ElapsedMilliseconds);
                if (!r.Thread.Join(left)) Log.Write(r.Source.Name, "sem resposta em " + timeoutMs + " ms");
                lists.Add(r.Last);
            }
            return Merge(lists);
        }

        /// <summary>Junta as listas. O mesmo Id vira uma linha so; a primeira fonte manda e as demais completam o nivel.</summary>
        public static List<DeviceInfo> Merge(List<List<DeviceInfo>> lists)
        {
            var result = new List<DeviceInfo>();
            var byId = new Dictionary<string, DeviceInfo>();
            int xboxBluetooth = 0;
            foreach (List<DeviceInfo> list in lists)
                foreach (DeviceInfo d in list)
                {
                    // Um controle Xbox por Bluetooth tambem aparece no XInput.
                    if (d.Id.StartsWith("bt:") && d.Name.IndexOf("xbox", StringComparison.OrdinalIgnoreCase) >= 0) xboxBluetooth++;
                    if (d.Id.StartsWith("xinput:") && xboxBluetooth-- > 0) continue;
                    DeviceInfo first;
                    if (!byId.TryGetValue(d.Id, out first)) { byId[d.Id] = d; result.Add(d); }
                    else if (!first.Level.HasValue && d.Level.HasValue)
                    {
                        first.Level = d.Level;
                        first.Charging |= d.Charging;
                        first.Detail = d.Detail;
                    }
                }
            return result;
        }
    }

    /// <summary>Log de erros em %APPDATA%\BatteryWidget\log.txt, limitado a 64 KB.</summary>
    public static class Log
    {
        const int MaxBytes = 64 * 1024;
        static readonly object gate = new object();
        static readonly Dictionary<string, string> last = new Dictionary<string, string>();

        public static void Write(string source, string message)
        {
            lock (gate)
            {
                string previous;
                if (last.TryGetValue(source, out previous) && previous == message) return; // nao repete a cada minuto
                last[source] = message;
                try
                {
                    Directory.CreateDirectory(Settings.Folder);
                    string path = Path.Combine(Settings.Folder, "log.txt");
                    if (File.Exists(path) && new FileInfo(path).Length > MaxBytes)
                    {
                        string text = File.ReadAllText(path);
                        File.WriteAllText(path, text.Substring(text.Length / 2), Encoding.UTF8);
                    }
                    File.AppendAllText(path, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " [" + source + "] " + message + Environment.NewLine, Encoding.UTF8);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
