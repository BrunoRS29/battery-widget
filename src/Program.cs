using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("Battery Widget")]
[assembly: System.Reflection.AssemblyVersion("0.5.0.0")]

namespace BatteryWidget
{
    public static class Program
    {
        const int PollMs = 60000, SourceTimeoutMs = 6000;

        static readonly AutoResetEvent refresh = new AutoResetEvent(false);
        static Application app;
        static MainWindow window;
        static Forms.NotifyIcon tray;
        static List<DeviceInfo> lastDevices;
        static DateTime lastTime;
        static bool quitting;

        [STAThread]
        public static void Main()
        {
            bool first;
            using (var mutex = new Mutex(true, @"Local\BatteryWidget.SingleInstance", out first))
            {
                if (!first) return;
                app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                CreateTray();
                CreateWindow();
                var t = new Thread(PollLoop) { IsBackground = true, Name = "Leitura" };
                t.Start();
                app.Run();
                tray.Visible = false;
                tray.Dispose();
            }
        }

        static void CreateWindow()
        {
            window = new MainWindow();
            window.RefreshRequested += delegate { refresh.Set(); };
            if (lastDevices != null) window.Update(lastDevices, lastTime);
            // Se o Explorer reiniciar, o Windows destroi a janela junto com a area de trabalho: recria.
            window.Closed += delegate
            {
                if (quitting) return;
                var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
                timer.Tick += delegate { timer.Stop(); if (!quitting) CreateWindow(); };
                timer.Start();
            };
            window.Show();
        }

        static void PollLoop()
        {
            // Em caso de aparelho repetido, a primeira fonte define nome e tipo.
            var scanner = new Scanner(SourceTimeoutMs, new AulaSonixSource(), new CorsairBragiSource(), new XentaSource(), new WeltrendHeadsetSource(),
                new BluetoothSource(), new GenericHidBatterySource(), new XInputSource());
            while (true)
            {
                List<DeviceInfo> found = scanner.Scan();
                app.Dispatcher.BeginInvoke(new Action(delegate
                {
                    lastDevices = found;
                    lastTime = DateTime.Now;
                    window.Update(found, lastTime);
                    tray.Text = TrayText(found);
                }));
                refresh.WaitOne(PollMs);
            }
        }

        static string TrayText(List<DeviceInfo> found)
        {
            var parts = new List<string>();
            foreach (DeviceInfo d in found)
                if (d.Level.HasValue && !Settings.IsHidden(d.Id))
                    parts.Add((Settings.CustomName(d.Id) ?? d.Name) + ": " + (d.LevelText ?? d.Level + "%"));
            string text = parts.Count > 0 ? string.Join("\n", parts) : "Battery Widget";
            return text.Length > 63 ? text.Substring(0, 62) + "\u2026" : text; // limite do NotifyIcon
        }

        static void CreateTray()
        {
            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("Atualizar agora", null, delegate { refresh.Set(); });
            var auto = new Forms.ToolStripMenuItem("Iniciar com o Windows");
            auto.Click += delegate
            {
                try { Settings.StartWithWindows = !Settings.StartWithWindows; }
                catch (Exception ex) { Forms.MessageBox.Show("N\u00E3o consegui alterar a inicializa\u00E7\u00E3o: " + ex.Message, "Battery Widget"); }
            };
            menu.Items.Add(auto);
            var showAll = new Forms.ToolStripMenuItem("Mostrar aparelhos ocultos");
            showAll.Click += delegate { Settings.ShowAll(); window.Render(); };
            menu.Items.Add(showAll);
            menu.Opening += delegate { auto.Checked = Settings.StartWithWindows; showAll.Enabled = Settings.AnyHidden; };
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("Sair", null, delegate { quitting = true; app.Shutdown(); });
            tray = new Forms.NotifyIcon { Icon = DrawIcon(), Text = "Battery Widget", ContextMenuStrip = menu, Visible = true };
        }

        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

        static Icon DrawIcon()
        {
            using (var bmp = new Bitmap(32, 32))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                using (var pen = new Pen(Color.White, 3))
                using (var green = new SolidBrush(Color.FromArgb(0x4C, 0xC3, 0x8A)))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.DrawRectangle(pen, 2, 8, 24, 16);
                    g.FillRectangle(Brushes.White, 28, 13, 3, 6);
                    g.FillRectangle(green, 6, 12, 13, 8);
                }
                IntPtr h = bmp.GetHicon();
                try { return (Icon)Icon.FromHandle(h).Clone(); }
                finally { DestroyIcon(h); }
            }
        }
    }
}
