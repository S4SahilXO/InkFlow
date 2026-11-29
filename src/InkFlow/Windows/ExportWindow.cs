using System.Windows;
using System.Windows.Controls;
using InkFlow.Services;
using InkFlow.UI;
using Microsoft.Win32;

namespace InkFlow.Windows
{
    public sealed class ExportWindow : Window
    {
        public ExportWindow(AppController app)
        {
            Ui.Dialog(this, Application.Current.MainWindow, "InkFlow · Export", 440, 470);
            var panel = new StackPanel { Margin = new Thickness(22) }; Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            panel.Children.Add(Ui.Text("Export an image", 23));
            panel.Children.Add(Ui.Text("Desktop exports capture all monitors once, or use the in-memory still image when Freeze is on. Check for private content first.", 12, true));
            var kind = new ComboBox { ItemsSource = new[] { "Annotations only · transparent PNG", "Desktop only · one explicit capture", "Desktop + annotations · one capture" }, SelectedIndex = 0 };
            Ui.Label(panel, "Include", kind);
            var format = new ComboBox { ItemsSource = new[] { "PNG", "JPEG · white background" }, SelectedIndex = 0 }; Ui.Label(panel, "Format", format);
            panel.Children.Add(Ui.Text("Laser ink, selection handles, spotlight and alignment guides are excluded. Annotation zoom is preserved.", 11, true));
            var export = Ui.Button("Choose file and export…", () => { });
            export.Click += async (s, e) =>
            {
                bool jpeg = format.SelectedIndex == 1; var selection = (ExportKind)kind.SelectedIndex;
                var dialog = new SaveFileDialog { Title = "Export InkFlow image", Filter = jpeg ? "JPEG image (*.jpg)|*.jpg" : "PNG image (*.png)|*.png", DefaultExt = jpeg ? ".jpg" : ".png", FileName = "InkFlow" };
                if (dialog.ShowDialog(this) != true) return;
                DialogResult = true;
                await app.ExportAsync(dialog.FileName, selection, jpeg);
            };
            panel.Children.Add(Ui.Row(Ui.Button("Cancel", () => Close()), export));
        }
    }
}
