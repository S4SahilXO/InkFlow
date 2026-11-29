using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using InkFlow.Models;
using InkFlow.Services;
using InkFlow.UI;

namespace InkFlow.Windows
{
    public sealed class LayersWindow : Window
    {
        private readonly AppController app;
        private readonly ListBox list = new ListBox { Height = 190, Margin = new Thickness(4), DisplayMemberPath = "Name" };
        private readonly TextBox name = Ui.Field("", "Layer name");
        private readonly CheckBox visible = Ui.Check("Visible", true), locked = Ui.Check("Lock editing", false);
        public LayersWindow(AppController app)
        {
            this.app = app; Ui.Dialog(this, Application.Current.MainWindow, "InkFlow · Layers", 450, 570);
            var panel = new StackPanel { Margin = new Thickness(18) }; Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            panel.Children.Add(Ui.Text("Layers", 23)); panel.Children.Add(Ui.Text("Top rows are above lower rows. Hidden layers are excluded from image exports. Layer changes and deletion support Undo.", 12, true));
            panel.Children.Add(list); Ui.Label(panel, "Layer name", name); panel.Children.Add(Ui.Row(visible, locked));
            list.SelectionChanged += (s, e) =>
            {
                var layer = list.SelectedItem as DrawingLayer;
                if (layer == null) return;
                name.Text = layer.Name; visible.IsChecked = layer.Visible; locked.IsChecked = layer.Locked;
                app.ActiveLayerId = layer.Id; app.Refresh();
            };
            panel.Children.Add(Ui.Row(Ui.Button("Add", Add), Ui.Button("Apply", Apply), Ui.Button("Move up", () => Move(1)), Ui.Button("Move down", () => Move(-1))));
            panel.Children.Add(Ui.Row(Ui.Button("Delete layer", Delete), Ui.Button("Clear layer", () =>
            {
                var layer = list.SelectedItem as DrawingLayer;
                if (layer == null || layer.Locked) { MessageBox.Show(this, "Unlock the selected layer first."); return; }
                app.Document.Remove(app.Document.Items.Where(a => a.LayerId == layer.Id).ToArray());
            }), Ui.Button("Done", () => Close())));
            panel.Children.Add(Ui.Text("New drawing and both eraser modes use the selected layer. At least one layer is retained. Layer selection itself does not modify the document.", 12, true));
            RefreshList(app.ActiveLayerId);
        }
        private void RefreshList(int id)
        {
            list.ItemsSource = null; list.ItemsSource = app.Document.Layers.Reverse().ToArray(); list.SelectedItem = app.Document.Layers.FirstOrDefault(l => l.Id == id) ?? app.Document.Layers.Last();
        }
        private void Add()
        {
            if (app.Document.Layers.Count >= 16) { MessageBox.Show(this, "The document supports up to 16 layers."); return; }
            var layers = app.Document.Layers.Select(l => l.Clone()).ToList(); int id = Enumerable.Range(0, 17).First(candidate => layers.All(l => l.Id != candidate));
            layers.Add(new DrawingLayer { Id = id, Name = "Layer " + (layers.Count + 1) });
            app.Document.SetLayers(layers); RefreshList(id);
        }
        private void Apply()
        {
            var layer = list.SelectedItem as DrawingLayer; string text = name.Text.Trim();
            if (layer == null) return;
            if (text.Length < 1 || text.Length > 40) { MessageBox.Show(this, "Use a name of 1–40 characters."); return; }
            var layers = app.Document.Layers.Select(l => l.Clone()).ToList(); var updated = layers.Single(l => l.Id == layer.Id);
            updated.Name = text; updated.Visible = visible.IsChecked == true; updated.Locked = locked.IsChecked == true;
            app.Document.SetLayers(layers); RefreshList(layer.Id);
        }
        private void Move(int delta)
        {
            var selected = list.SelectedItem as DrawingLayer; if (selected == null) return;
            var layers = app.Document.Layers.Select(l => l.Clone()).ToList(); int index = layers.FindIndex(l => l.Id == selected.Id); int target = index + delta;
            if (target < 0 || target >= layers.Count) return;
            var value = layers[index]; layers.RemoveAt(index); layers.Insert(target, value); app.Document.SetLayers(layers); RefreshList(selected.Id);
        }
        private void Delete()
        {
            var layer = list.SelectedItem as DrawingLayer;
            if (layer == null || layer.Locked || app.Document.Layers.Count <= 1) { MessageBox.Show(this, "Unlock the layer and retain at least one layer."); return; }
            int count = app.Document.Items.Count(a => a.LayerId == layer.Id);
            if (count > 0 && MessageBox.Show(this, "Delete this layer and its " + count + " annotations? You can undo this after closing Layers.", "InkFlow", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            app.Document.SetLayers(app.Document.Layers.Where(l => l.Id != layer.Id)); RefreshList(app.ActiveLayerId);
        }
    }
}
