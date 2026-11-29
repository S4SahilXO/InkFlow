using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using InkFlow.Models;
using InkFlow.Services;
using InkFlow.UI;

namespace InkFlow.Windows
{
    public sealed class TextEditorWindow : Window
    {
        public TextEditorWindow(AppController app, Annotation existing, Point location, bool defaultsOnly)
        {
            Ui.Dialog(this, Application.Current.MainWindow, defaultsOnly ? "InkFlow · Text style" : "InkFlow · Text annotation", 520, 500);
            var a = (existing ?? app.TextDefaults).Clone();
            var panel = new StackPanel { Margin = new Thickness(20) }; Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            panel.Children.Add(Ui.Text(defaultsOnly ? "Text style" : existing == null ? "Add text" : "Edit text", 23));
            var family = new ComboBox { IsEditable = false, ItemsSource = Fonts.SystemFontFamilies.Select(f => f.Source).Where(f => f.IndexOfAny(new[] { ':', '/', '\\', '#' }) < 0).OrderBy(f => f).ToArray(), SelectedItem = a.FontFamily };
            if (family.SelectedItem == null) family.SelectedItem = "Segoe UI";
            Ui.Label(panel, "Font", family);
            var colorField = Ui.Field(existing?.Color ?? app.Preferences.Color, "Text color"); Ui.Label(panel, "Text color · #RRGGBB or #AARRGGBB", colorField);
            var fontSize = Ui.Field(a.FontSize.ToString(), "Font size", 70); var width = Ui.Field(a.TextWidth.ToString(), "Text box width", 70); var height = Ui.Field(a.TextHeight.ToString(), "Text box height", 70);
            panel.Children.Add(Ui.Row(Ui.Text("Size"), fontSize, Ui.Text("Width"), width, Ui.Text("Height"), height));
            var bold = Ui.Check("Bold", a.Bold); var italic = Ui.Check("Italic", a.Italic); var underline = Ui.Check("Underline", a.Underline); var background = Ui.Check("Dark background", a.TextBackground);
            panel.Children.Add(Ui.Row(bold, italic, underline)); panel.Children.Add(background);
            var text = Ui.Field(existing?.Text ?? "", "Annotation text"); text.AcceptsReturn = true; text.TextWrapping = TextWrapping.Wrap; text.Height = 155; text.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; text.MaxLength = 10000;
            if (!defaultsOnly) panel.Children.Add(text);
            panel.Children.Add(Ui.Text("Use Select to move or resize. Double-click selected text to edit.", 12, true));
            panel.Children.Add(Ui.Row(Ui.Button("Cancel", () => Close()), Ui.Button(defaultsOnly ? "Save style" : "Apply text", () =>
            {
                double fs, w, h; Color textColor;
                if (!ColorsEx.TryParse(colorField.Text.Trim(), out textColor)) { MessageBox.Show(this, "Enter a valid text color."); return; }
                if (!double.TryParse(fontSize.Text, out fs) || !Core.Storage.Within(fs, 8, 200) || !double.TryParse(width.Text, out w) || !Core.Storage.Within(w, 30, 4000) || !double.TryParse(height.Text, out h) || !Core.Storage.Within(h, 30, 4000) || family.SelectedItem == null) { MessageBox.Show(this, "Use font size 8–200 and box dimensions 30–4000."); return; }
                a.FontFamily = family.SelectedItem.ToString(); a.FontSize = fs; a.TextWidth = w; a.TextHeight = h; a.Bold = bold.IsChecked == true; a.Italic = italic.IsChecked == true; a.Underline = underline.IsChecked == true; a.TextBackground = background.IsChecked == true;
                app.TextDefaults = a.Clone();
                if (!defaultsOnly)
                {
                    if (string.IsNullOrWhiteSpace(text.Text)) { MessageBox.Show(this, "Type some text first."); return; }
                    a.Tool = Tool.Text; a.LayerId = existing?.LayerId ?? app.ActiveLayerId; a.Text = text.Text; a.Color = textColor.ToString(); a.Opacity = existing?.Opacity ?? app.Preferences.PenOpacity;
                    a.Points = existing?.Points.Select(p => new InkPoint(p.X, p.Y)).ToList() ?? new System.Collections.Generic.List<InkPoint> { new InkPoint(location.X, location.Y) };
                    if (existing == null) app.Add(a); else app.Document.Replace(existing, a);
                }
                DialogResult = true;
            })));
            Loaded += (s, e) => { if (!defaultsOnly) text.Focus(); };
        }
    }
}
