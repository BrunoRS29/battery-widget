using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace BatteryWidget
{
    /// <summary>Seta circular no canto do cartao. Gira enquanto a leitura pedida esta em andamento.</summary>
    sealed class RefreshButton : Button
    {
        const string Arrow = "M9.9,8.25 A4.5,4.5 0 1 1 9.9,3.75 M10.5,1.2 V4 H7.7"; // area de 12 x 12
        const double TurnMs = 800;

        static readonly Brush Idle = new SolidColorBrush(Color.FromRgb(0x8E, 0x94, 0xA0));
        static readonly Brush Hover = Brushes.White;

        readonly RotateTransform turn = new RotateTransform();
        readonly Path glyph = new Path
        {
            Data = Geometry.Parse(Arrow), Stroke = Idle, StrokeThickness = 1.2, Width = 12, Height = 12,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
            RenderTransformOrigin = new Point(0.5, 0.5)
        };

        public bool Busy { get; private set; }

        public RefreshButton()
        {
            // So o desenho: fundo transparente para a area toda responder ao clique.
            var area = new FrameworkElementFactory(typeof(Border));
            area.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            var content = new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            content.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            area.AppendChild(content);
            Template = new ControlTemplate(typeof(Button)) { VisualTree = area };

            glyph.RenderTransform = turn;
            Content = glyph;
            Width = Height = 18;
            Focusable = false;
            ToolTip = "Atualizar agora";
            AutomationProperties.SetName(this, "Atualizar agora");
            MouseEnter += delegate { glyph.Stroke = Hover; };
            MouseLeave += delegate { glyph.Stroke = Idle; };
        }

        public void Start()
        {
            Busy = true;
            turn.BeginAnimation(RotateTransform.AngleProperty,
                new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(TurnMs)) { RepeatBehavior = RepeatBehavior.Forever });
        }

        /// <summary>Termina a volta atual em vez de parar no meio.</summary>
        public void Stop()
        {
            if (!Busy) return;
            var rest = new DoubleAnimation(360, TimeSpan.FromMilliseconds(TurnMs * (1 - turn.Angle / 360)));
            rest.Completed += delegate { Busy = false; };
            turn.BeginAnimation(RotateTransform.AngleProperty, rest);
        }
    }
}
