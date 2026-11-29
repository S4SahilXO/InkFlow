using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using InkFlow.Models;
using InkFlow.Services;
using InkFlow.UI;

namespace InkFlow.Windows
{
    public sealed class ColorPickerWindow : Window
    {
        private readonly AppController app;
        private readonly Slider red, green, blue, alpha, hue, saturation, value, opacity;
        private readonly TextBox hex;
        private readonly Border preview = new Border { Height = 54, CornerRadius = new CornerRadius(8), Margin = new Thickness(4, 6, 4, 12) };
        private readonly WrapPanel favoritePanel = new WrapPanel();
        private readonly List<string> favorites;
        private readonly List<Palette> palettes;
        private readonly ComboBox paletteBox = new ComboBox();
        private readonly TextBox paletteName = Ui.Field("My palette", "Palette name", 165);
        private bool syncing;
        public ColorPickerWindow(AppController app)
        {
            this.app = app; Ui.Dialog(this, Application.Current.MainWindow, "InkFlow · Color studio", 440, 720);
            favorites = app.Preferences.Favorites.ToList(); palettes = app.Preferences.Palettes.Select(p => new Palette { Name = p.Name, Colors = p.Colors.ToList() }).ToList();
            var panel = new StackPanel { Margin = new Thickness(18) }; Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            panel.Children.Add(Ui.Text("Make it yours", 23)); panel.Children.Add(Ui.Text("Colors and palettes stay on this PC.", 12, true)); panel.Children.Add(preview);
            hex = Ui.Field(app.Preferences.Color, "HEX color"); Ui.Label(panel, "HEX · #RRGGBB or #AARRGGBB", hex);
            Color color = ColorsEx.Parse(app.Preferences.Color);
            red = Ui.Slider(0, 255, color.R, "Red"); green = Ui.Slider(0, 255, color.G, "Green"); blue = Ui.Slider(0, 255, color.B, "Blue"); alpha = Ui.Slider(0, 255, color.A, "Alpha");
            hue = Ui.Slider(0, 360, 0, "Hue"); saturation = Ui.Slider(0, 1, 1, "Saturation"); value = Ui.Slider(0, 1, 1, "Value");
            var tabs = new TabControl { Margin = new Thickness(3, 8, 3, 4) };
            var rgb = new StackPanel { Margin = new Thickness(8) }; Ui.Label(rgb, "Red", red); Ui.Label(rgb, "Green", green); Ui.Label(rgb, "Blue", blue);
            var hsv = new StackPanel { Margin = new Thickness(8) }; Ui.Label(hsv, "Hue", hue); Ui.Label(hsv, "Saturation", saturation); Ui.Label(hsv, "Value", value);
            tabs.Items.Add(new TabItem { Header = "RGB", Content = rgb }); tabs.Items.Add(new TabItem { Header = "HSV", Content = hsv }); panel.Children.Add(tabs);
            Ui.Label(panel, "Color alpha", alpha);
            opacity = Ui.Slider(.05, 1, app.Preferences.PenOpacity, "Stroke opacity"); Ui.Label(panel, "Stroke opacity (in addition to color alpha)", opacity);
            foreach (var slider in new[] { red, green, blue, alpha }) slider.ValueChanged += (s, e) => { if (!syncing) SetColor(Color.FromArgb((byte)alpha.Value, (byte)red.Value, (byte)green.Value, (byte)blue.Value)); };
            foreach (var slider in new[] { hue, saturation, value }) slider.ValueChanged += (s, e) => { if (!syncing) SetColor(FromHsv(hue.Value, saturation.Value, value.Value, (byte)alpha.Value)); };
            hex.TextChanged += (s, e) => { Color parsed; if (!syncing && ColorsEx.TryParse(hex.Text.Trim(), out parsed)) SetColor(parsed); };
            panel.Children.Add(Ui.Heading("Favorites · click to edit")); panel.Children.Add(favoritePanel);
            panel.Children.Add(Ui.Row(Ui.Button("Add color", () => { if (favorites.Count < 24 && !favorites.Contains(hex.Text)) { favorites.Add(CurrentColor().ToString()); RefreshFavorites(); } }), Ui.Button("Remove color", () => { favorites.Remove(CurrentColor().ToString()); RefreshFavorites(); })));
            if (app.Preferences.RecentColors.Count > 0)
            {
                panel.Children.Add(Ui.Heading("Recent")); var recent = new WrapPanel();
                foreach (var c in app.Preferences.RecentColors) recent.Children.Add(Swatch(c)); panel.Children.Add(recent);
            }
            panel.Children.Add(Ui.Heading("Named palettes")); panel.Children.Add(paletteBox);
            paletteBox.SelectionChanged += (s, e) => { var p = paletteBox.SelectedItem as Palette; if (p != null) { favorites.Clear(); favorites.AddRange(p.Colors); paletteName.Text = p.Name; RefreshFavorites(); } };
            panel.Children.Add(Ui.Row(paletteName, Ui.Button("Save palette", () =>
            {
                string name = paletteName.Text.Trim(); if (name.Length == 0 || name.Length > 40) { MessageBox.Show(this, "Use a palette name of 1–40 characters."); return; }
                var p = palettes.FirstOrDefault(x => x.Name == name);
                if (p == null) { if (palettes.Count >= 16) return; p = new Palette { Name = name }; palettes.Add(p); }
                p.Colors = favorites.ToList(); RefreshPalettes();
            })));
            panel.Children.Add(Ui.Row(Ui.Button("Delete palette", () => { var p = paletteBox.SelectedItem as Palette; if (p != null) { palettes.Remove(p); RefreshPalettes(); } }), Ui.Button("Cancel", () => Close()), Ui.Button("Use color", Apply)));
            RefreshPalettes(); RefreshFavorites(); SetColor(color);
        }
        private Button Swatch(string c)
        {
            var b = Ui.Button(c, () => SetColor(ColorsEx.Parse(c)), c); b.Content = null; b.Width = 28; b.Height = 28; b.Padding = new Thickness(0); b.Background = new SolidColorBrush(ColorsEx.Parse(c)); return b;
        }
        private void RefreshFavorites() { favoritePanel.Children.Clear(); foreach (var c in favorites) favoritePanel.Children.Add(Swatch(c)); }
        private void RefreshPalettes() { paletteBox.ItemsSource = null; paletteBox.DisplayMemberPath = "Name"; paletteBox.ItemsSource = palettes; }
        private Color CurrentColor() => Color.FromArgb((byte)alpha.Value, (byte)red.Value, (byte)green.Value, (byte)blue.Value);
        private void SetColor(Color c)
        {
            syncing = true;
            red.Value = c.R; green.Value = c.G; blue.Value = c.B; alpha.Value = c.A; hex.Text = c.ToString(); preview.Background = new SolidColorBrush(c);
            double r = c.R / 255d, g = c.G / 255d, b = c.B / 255d, max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min;
            double h = d == 0 ? 0 : max == r ? ((g - b) / d) % 6 : max == g ? (b - r) / d + 2 : (r - g) / d + 4;
            hue.Value = (h * 60 + 360) % 360; saturation.Value = max == 0 ? 0 : d / max; value.Value = max; syncing = false;
        }
        public static Color FromHsv(double h, double s, double v, byte a = 255)
        {
            double c = v * s, x = c * (1 - Math.Abs((h / 60) % 2 - 1)), m = v - c; double r = 0, g = 0, b = 0;
            if (h < 60) { r = c; g = x; } else if (h < 120) { r = x; g = c; } else if (h < 180) { g = c; b = x; } else if (h < 240) { g = x; b = c; } else if (h < 300) { r = x; b = c; } else { r = c; b = x; }
            return Color.FromArgb(a, (byte)Math.Round((r + m) * 255), (byte)Math.Round((g + m) * 255), (byte)Math.Round((b + m) * 255));
        }
        private void Apply()
        {
            Color c; if (!ColorsEx.TryParse(hex.Text.Trim(), out c)) { MessageBox.Show(this, "Enter a valid #RRGGBB or #AARRGGBB color."); return; }
            app.Preferences.Favorites = favorites; app.Preferences.Palettes = palettes; app.Preferences.PenOpacity = opacity.Value; app.SetColor(c.ToString()); DialogResult = true;
        }
    }
}
