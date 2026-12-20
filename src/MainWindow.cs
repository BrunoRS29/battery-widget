using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace BatteryWidget
{
    public sealed class MainWindow : Window
    {
        const int GWL_EXSTYLE = -20, GWLP_HWNDPARENT = -8;
        const int WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
        const int WM_WINDOWPOSCHANGING = 0x46;
        const int SWP_NOZORDER = 0x4;
        const double CardWidth = 220, ShadowSpace = 16;

        [StructLayout(LayoutKind.Sequential)]
        struct WINDOWPOS { public IntPtr hwnd, hwndInsertAfter; public int x, y, cx, cy, flags; }

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);

        /// <summary>Ultimo nivel conhecido, mostrado apagado enquanto o aparelho dorme.</summary>
        sealed class LastReading { public int Level; public string Text; public DateTime Time; }

        static readonly Brush Muted = new SolidColorBrush(Color.FromRgb(0x8E, 0x94, 0xA0));
        static readonly Dictionary<string, LastReading> lastReadings = new Dictionary<string, LastReading>();

        readonly StackPanel list = new StackPanel();
        readonly Dictionary<string, DeviceRow> rows = new Dictionary<string, DeviceRow>();
        readonly TextBlock empty = new TextBlock { Text = "procurando aparelhos\u2026", FontSize = 11.5, Foreground = Muted, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 6) };
        readonly TextBlock updated = new TextBlock
        {
            FontSize = 9.5, Foreground = Muted, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, 4), Opacity = 0, IsHitTestVisible = false
        };
        readonly RefreshButton refresh = new RefreshButton
        {
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 3, 3, 0), Opacity = 0
        };
        List<DeviceInfo> devices = new List<DeviceInfo>();

        public event Action RefreshRequested;

        public MainWindow()
        {
            Title = "Battery Widget";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = null;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = false;
            Width = CardWidth + 2 * ShadowSpace;
            SizeToContent = SizeToContent.Height;
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            UseLayoutRounding = true;

            var content = new StackPanel { Margin = new Thickness(18, 12, 18, 17) };
            content.Children.Add(empty);
            content.Children.Add(list);

            // A sombra fica em uma camada separada para nao borrar o texto.
            var back = new Border
            {
                CornerRadius = new CornerRadius(14),
                Background = new SolidColorBrush(Color.FromArgb(0xCC, 0x1E, 0x1F, 0x24)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x22, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Effect = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 3, Direction = 270, Opacity = 0.35, Color = Colors.Black }
            };
            var card = new Grid { Margin = new Thickness(ShadowSpace) };
            card.Children.Add(back);
            card.Children.Add(content);
            card.Children.Add(updated);
            card.Children.Add(refresh);
            card.MouseLeftButtonDown += OnDrag;
            // Sem isso o menu nao fecharia ao clicar fora: a janela normalmente nao recebe foco.
            card.PreviewMouseRightButtonDown += delegate { SetForegroundWindow(new WindowInteropHelper(this).Handle); };
            card.MouseEnter += delegate { Fade(updated, 1, 180); Fade(refresh, 1, 180); };
            card.MouseLeave += delegate { Fade(updated, 0, 250); Fade(refresh, 0, 250); };
            refresh.Click += delegate
            {
                if (refresh.Busy || RefreshRequested == null) return;
                refresh.Start();
                RefreshRequested();
            };
            Content = card;

            WindowStartupLocation = WindowStartupLocation.Manual;
            PlaceWindow();
            Opacity = 0;
            Loaded += delegate { Fade(this, 1, 600); };
        }

        static void Fade(UIElement e, double to, int ms)
        {
            e.BeginAnimation(OpacityProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms)));
        }

        void PlaceWindow()
        {
            double l, t;
            var screens = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
            // A margem da sombra pode passar da borda; o cartao precisa estar na tela.
            if (Settings.LoadPosition(out l, out t) && screens.Contains(new Rect(l + ShadowSpace, t + ShadowSpace, 60, 40))) { Left = l; Top = t; return; }
            Rect area = SystemParameters.WorkArea;
            Left = area.Right - Width - 24 + ShadowSpace;
            Top = area.Top + 24 - ShadowSpace;
        }

        void OnDrag(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState != MouseButtonState.Pressed) return;
            DragMove();
            Settings.SavePosition(Left, Top);
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            IntPtr h = new WindowInteropHelper(this).Handle;
            long ex = GetWindowLongPtr(h, GWL_EXSTYLE).ToInt64();
            SetWindowLongPtr(h, GWL_EXSTYLE, new IntPtr(ex | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE));
            // Pertencer a area de trabalho mantem o widget visivel com Win+D.
            IntPtr progman = FindWindow("Progman", null);
            if (progman != IntPtr.Zero) SetWindowLongPtr(h, GWLP_HWNDPARENT, progman);
            HwndSource.FromHwnd(h).AddHook(KeepAtBottom);
        }

        static IntPtr KeepAtBottom(IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == WM_WINDOWPOSCHANGING)
            {
                var p = (WINDOWPOS)Marshal.PtrToStructure(l, typeof(WINDOWPOS));
                if ((p.flags & SWP_NOZORDER) == 0)
                {
                    p.hwndInsertAfter = new IntPtr(1); // HWND_BOTTOM
                    Marshal.StructureToPtr(p, l, false);
                }
            }
            return IntPtr.Zero;
        }

        static string DisplayName(DeviceInfo d) { return Settings.CustomName(d.Id) ?? d.Name; }

        public void Update(List<DeviceInfo> found, DateTime time)
        {
            devices = found;
            foreach (DeviceInfo d in found)
                if (d.Online && d.Level.HasValue)
                    lastReadings[d.Id] = new LastReading { Level = d.Level.Value, Text = d.LevelText, Time = time };
            updated.Text = "atualizado " + time.ToString("HH:mm");
            refresh.Stop();
            Render();
        }

        /// <summary>Redesenha com os dados atuais (depois de renomear, ocultar ou reexibir).</summary>
        public void Render()
        {
            var visible = devices.FindAll(delegate(DeviceInfo d) { return !Settings.IsHidden(d.Id); });
            visible.Sort(delegate(DeviceInfo a, DeviceInfo b)
            {
                int c = a.Kind.CompareTo(b.Kind);
                if (c == 0) c = string.Compare(DisplayName(a), DisplayName(b), StringComparison.CurrentCultureIgnoreCase);
                return c != 0 ? c : string.CompareOrdinal(a.Id, b.Id);
            });

            foreach (string id in new List<string>(rows.Keys))
            {
                if (visible.Exists(delegate(DeviceInfo d) { return d.Id == id; })) continue;
                DeviceRow gone = rows[id];
                rows.Remove(id);
                gone.FadeOut(delegate { list.Children.Remove(gone); UpdateEmpty(); });
            }

            for (int i = 0; i < visible.Count; i++)
            {
                DeviceInfo d = visible[i];
                DeviceRow row;
                if (!rows.TryGetValue(d.Id, out row))
                {
                    row = new DeviceRow();
                    rows[d.Id] = row;
                }
                if (list.Children.IndexOf(row) != i)
                {
                    list.Children.Remove(row);
                    list.Children.Insert(i, row);
                }
                row.Margin = new Thickness(0, i == 0 ? 0 : 10, 0, 0);
                row.ContextMenu = BuildMenu(d);
                ShowDevice(row, d);
            }
            UpdateEmpty();
        }

        void UpdateEmpty()
        {
            empty.Text = devices.Count > 0 ? "aparelhos ocultos" : "nenhum aparelho sem fio";
            empty.Visibility = list.Children.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        static void ShowDevice(DeviceRow row, DeviceInfo d)
        {
            int? level = d.Level;
            string text = d.LevelText;
            string name = DisplayName(d);
            string tip = name == d.Name ? name : name + " (" + d.Name + ")";
            if (level.HasValue) tip += "\n" + (text != null ? "Bateria " + text : level + "%") + (d.Charging ? " \u00B7 carregando" : "");
            if (d.Detail.Length > 0) tip += "\n" + d.Detail;
            LastReading last;
            if (!d.Online && !level.HasValue && lastReadings.TryGetValue(d.Id, out last))
            {
                level = last.Level;
                text = last.Text;
                tip += "\n\u00DAltima leitura \u00E0s " + last.Time.ToString("HH:mm");
            }
            row.Show(d, name, level, text, tip);
        }

        ContextMenu BuildMenu(DeviceInfo d)
        {
            var rename = new MenuItem { Header = "Renomear\u2026" };
            rename.Click += delegate
            {
                var dialog = new RenameDialog(DisplayName(d), d.Name);
                if (dialog.ShowDialog() != true) return;
                Settings.Rename(d.Id, dialog.NewName.Trim() == d.Name ? "" : dialog.NewName);
                Render();
            };
            var hide = new MenuItem { Header = "Ocultar" };
            hide.Click += delegate { Settings.Hide(d.Id); Render(); };
            var menu = new ContextMenu();
            menu.Items.Add(rename);
            menu.Items.Add(hide);
            return menu;
        }
    }
}
