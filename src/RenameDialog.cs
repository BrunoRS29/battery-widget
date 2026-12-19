using System.Windows;
using System.Windows.Controls;

namespace BatteryWidget
{
    sealed class RenameDialog : Window
    {
        readonly TextBox box = new TextBox { Padding = new Thickness(4), MaxLength = 40 };

        public string NewName { get { return box.Text; } }

        public RenameDialog(string current, string original)
        {
            Title = "Renomear aparelho";
            Width = 320;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = false;
            Topmost = true;

            box.Text = current;
            var ok = new Button { Content = "Salvar", IsDefault = true, Width = 80, Padding = new Thickness(0, 3, 0, 3) };
            var cancel = new Button { Content = "Cancelar", IsCancel = true, Width = 80, Padding = new Thickness(0, 3, 0, 3), Margin = new Thickness(8, 0, 0, 0) };
            ok.Click += delegate { DialogResult = true; };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);
            var panel = new StackPanel { Margin = new Thickness(16) };
            panel.Children.Add(box);
            panel.Children.Add(new TextBlock { Text = "Deixe vazio para voltar a \u201C" + original + "\u201D.", FontSize = 11, Opacity = 0.65, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap });
            panel.Children.Add(buttons);
            Content = panel;
            Loaded += delegate { Activate(); box.Focus(); box.SelectAll(); };
        }
    }
}
