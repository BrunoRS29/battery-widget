using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace BatteryWidget
{
    /// <summary>Icones de linha desenhados em uma area de 22 x 20.</summary>
    static class Icons
    {
        public const string Bolt = "M6,0 L0,8 H4 L3,14 L9,5.5 H5 Z";

        public static string For(DeviceKind kind)
        {
            switch (kind)
            {
                case DeviceKind.Keyboard:
                    return "M3,3 H19 A2,2 0 0 1 21,5 V15 A2,2 0 0 1 19,17 H3 A2,2 0 0 1 1,15 V5 A2,2 0 0 1 3,3 Z " +
                        "M5,7 H5.01 M9,7 H9.01 M13,7 H13.01 M17,7 H17.01 M5,10 H5.01 M9,10 H9.01 M13,10 H13.01 M17,10 H17.01 M7,13.5 H15";
                case DeviceKind.Mouse:
                    return "M11,1.5 A5.5,5.5 0 0 1 16.5,7 V13 A5.5,5.5 0 0 1 5.5,13 V7 A5.5,5.5 0 0 1 11,1.5 Z M11,5.5 V8.5";
                case DeviceKind.Headset:
                    return "M3,11 V9.5 A8,8 0 0 1 19,9.5 V11 " +
                        "M3,11 H5 A1,1 0 0 1 6,12 V15 A1,1 0 0 1 5,16 H4 A2,2 0 0 1 2,14 V12 A1,1 0 0 1 3,11 Z " +
                        "M19,11 H17 A1,1 0 0 0 16,12 V15 A1,1 0 0 0 17,16 H18 A2,2 0 0 0 20,14 V12 A1,1 0 0 0 19,11 Z " +
                        "M18,16 A3,3 0 0 1 15,18.8 H12";
                case DeviceKind.Earbuds:
                    return "M8,9 A3.5,3.5 0 1 1 8,2 V17 M14,9 A3.5,3.5 0 1 0 14,2 V17";
                case DeviceKind.Speaker:
                    return "M7,1.5 H15 A2,2 0 0 1 17,3.5 V16.5 A2,2 0 0 1 15,18.5 H7 A2,2 0 0 1 5,16.5 V3.5 A2,2 0 0 1 7,1.5 Z " +
                        "M11,5 H11.01 M8,12.5 A3,3 0 1 1 14,12.5 A3,3 0 1 1 8,12.5 Z";
                case DeviceKind.Gamepad:
                    return "M7,4.5 H15 A5,5 0 0 1 19.8,8.5 L21,14 A2.2,2.2 0 0 1 17,15.5 L15,13 H7 L5,15.5 A2.2,2.2 0 0 1 1,14 L2.2,8.5 A5,5 0 0 1 7,4.5 Z " +
                        "M7.5,7.2 V10.2 M6,8.7 H9 M13.5,9.7 H13.51 M15.7,7.7 H15.71";
                default:
                    return "M4,5.5 H16 A2,2 0 0 1 18,7.5 V12.5 A2,2 0 0 1 16,14.5 H4 A2,2 0 0 1 2,12.5 V7.5 A2,2 0 0 1 4,5.5 Z M20.5,8.5 V11.5 M5.5,8.5 V11.5";
            }
        }
    }

    /// <summary>Uma linha do cartao: icone, nome, estado discreto, valor e barra.</summary>
    sealed class DeviceRow : StackPanel
    {
        public const double BarWidth = 184;
        const double OfflineOpacity = 0.45;

        static readonly Color Teal = Color.FromRgb(0x3F, 0xD0, 0xB0);
        static readonly Color Amber = Color.FromRgb(0xF2, 0xB8, 0x4B);
        static readonly Color SoftRed = Color.FromRgb(0xF0, 0x71, 0x78);
        static readonly Brush Soft = new SolidColorBrush(Color.FromRgb(0xC9, 0xCD, 0xD6));
        static readonly Brush Muted = new SolidColorBrush(Color.FromRgb(0x8E, 0x94, 0xA0));

        readonly Path icon = new Path
        {
            Stroke = Soft, StrokeThickness = 1.4,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
            Width = 22, Height = 20, VerticalAlignment = VerticalAlignment.Center
        };
        readonly Path bolt = new Path
        {
            Data = Geometry.Parse(Icons.Bolt), Fill = new SolidColorBrush(Teal), Stretch = Stretch.Uniform, Height = 11,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 2, 5, 0)
        };
        readonly TextBlock label = new TextBlock { FontSize = 13, Foreground = Soft, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 8, 0), TextTrimming = TextTrimming.CharacterEllipsis };
        readonly TextBlock status = new TextBlock { FontSize = 10.5, Foreground = Muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 2, 8, 0) };
        readonly TextBlock value = new TextBlock { FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI"), VerticalAlignment = VerticalAlignment.Center };
        readonly Grid track = new Grid { Width = BarWidth, Height = 3.5, Margin = new Thickness(0, 5, 0, 0), UseLayoutRounding = false };
        readonly Border fill = new Border { Width = 0, CornerRadius = new CornerRadius(1.75), HorizontalAlignment = HorizontalAlignment.Left };
        readonly TextBlock tip = new TextBlock { FontSize = 11.5, Foreground = Soft, LineHeight = 17 };
        DeviceKind? kind;
        bool pulsing;

        public DeviceRow()
        {
            Background = Brushes.Transparent; // a linha inteira responde ao mouse
            Opacity = 0;                      // surge com a primeira atualizacao
            var line = new DockPanel { Height = 28 };
            DockPanel.SetDock(icon, Dock.Left);
            DockPanel.SetDock(value, Dock.Right);
            DockPanel.SetDock(status, Dock.Right);
            DockPanel.SetDock(bolt, Dock.Right);
            line.Children.Add(icon);
            line.Children.Add(value);
            line.Children.Add(status);
            line.Children.Add(bolt);
            line.Children.Add(label);
            Children.Add(line);
            track.Children.Add(new Border { CornerRadius = new CornerRadius(1.75), Background = new SolidColorBrush(Color.FromArgb(0x1F, 255, 255, 255)) });
            track.Children.Add(fill);
            Children.Add(track);
            ToolTip = new ToolTip
            {
                Content = tip,
                Background = new SolidColorBrush(Color.FromRgb(0x26, 0x28, 0x2F)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x33, 255, 255, 255)),
                Padding = new Thickness(10, 7, 10, 7)
            };
        }

        public void Show(DeviceInfo d, string name, int? level, string levelText, string tooltip)
        {
            if (kind != d.Kind) { kind = d.Kind; icon.Data = Geometry.Parse(Icons.For(d.Kind)); }
            label.Text = name;
            status.Text = d.Online || !level.HasValue ? d.Status : ""; // a linha apagada ja mostra que dorme
            tip.Text = tooltip;
            bolt.Visibility = d.Charging ? Visibility.Visible : Visibility.Collapsed;

            bool number = level.HasValue && levelText == null;
            value.Text = number ? level.Value + "%" : levelText ?? "\u2013";
            value.FontSize = number ? 22 : 15;
            value.FontWeight = number ? FontWeights.Light : FontWeights.Normal;
            value.Foreground = level.HasValue ? Brushes.White : Muted;

            track.Visibility = level.HasValue ? Visibility.Visible : Visibility.Collapsed;
            int l = level ?? 0;
            Color c = l > 50 ? Teal : l >= 20 ? Amber : SoftRed;
            fill.Background = new LinearGradientBrush(Color.FromArgb(0xB0, c.R, c.G, c.B), c, 0);
            fill.BeginAnimation(WidthProperty, Ease(BarWidth * l / 100.0, 700));
            BeginAnimation(OpacityProperty, Ease(d.Online ? 1 : OfflineOpacity, 400));
            Pulse(d.Charging && level.HasValue);
        }

        public void FadeOut(Action done)
        {
            IsHitTestVisible = false;
            Pulse(false);
            DoubleAnimation a = Ease(0, 300);
            a.Completed += delegate { done(); };
            BeginAnimation(OpacityProperty, a);
        }

        static DoubleAnimation Ease(double to, int ms)
        {
            return new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        }

        void Pulse(bool on)
        {
            if (on == pulsing) return;
            pulsing = on;
            if (!on) { fill.BeginAnimation(OpacityProperty, null); return; }
            var a = new DoubleAnimation(1, 0.5, TimeSpan.FromSeconds(1.4))
            {
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            };
            Timeline.SetDesiredFrameRate(a, 20);
            fill.BeginAnimation(OpacityProperty, a);
        }
    }
}
