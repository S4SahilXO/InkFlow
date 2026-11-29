using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using InkFlow.Models;
using InkFlow.Core;
using InkFlow.Services;
using InkFlow.UI;
using Forms = System.Windows.Forms;

namespace InkFlow.Windows
{
    public sealed class DrawingOverlayWindow : Window
    {
        private readonly AppController app;
        public Forms.Screen Display { get; }
        public DrawingSurface Surface { get; }
        private BitmapSource frozenImage;
        public BitmapSource FrozenImage { get => frozenImage; set { frozenImage = value; Surface.InvalidateVisual(); } }
        public DrawingOverlayWindow(AppController app, Forms.Screen display)
        {
            this.app = app; Display = display;
            Title = "InkFlow drawing overlay"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true; Background = Brushes.Transparent; Topmost = true; ShowInTaskbar = false; ShowActivated = false;
            Left = 0; Top = 0; Width = display.Bounds.Width; Height = display.Bounds.Height;
            Surface = new DrawingSurface(app, this); Content = Surface;
            SourceInitialized += (s, e) =>
            {
                if (!Native.OverlayStyle(this, true)) throw new InvalidOperationException("Windows rejected the overlay input style. InkFlow cannot safely open the drawing layer.");
                HwndSource.FromHwnd(new WindowInteropHelper(this).Handle).AddHook(MessageHook);
            };
        }
        private IntPtr MessageHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == 0x0084)
            {
                Point point = Native.HitTestPoint(lParam);
                if (InputRegions.Crosses(app.GetUiExclusions(), point, point)) { handled = true; return new IntPtr(-1); }
            }
            if (msg == 0x02E0) Dispatcher.BeginInvoke(new Action(PlaceOnMonitor));
            return IntPtr.Zero;
        }
        public void PlaceOnMonitor()
        {
            var r = Display.Bounds;
            if (!Native.SetWindowPos(new WindowInteropHelper(this).Handle, new IntPtr(-1), r.X, r.Y, r.Width, r.Height, 0x10)) throw new InvalidOperationException("Windows could not position an InkFlow display overlay.");
            Surface.InvalidateVisual();
        }
        public void PassThrough(bool passThrough)
        {
            if (!Native.OverlayStyle(this, passThrough))
            {
                Hide(); Surface.IsHitTestVisible = false; app.Notify("Overlay hidden because Windows rejected its input style."); return;
            }
            Surface.IsHitTestVisible = !passThrough;
        }
        public void UpdateMode()
        {
            PassThrough(app.Mode != InputMode.Drawing || app.Busy);
            Surface.Cursor = app.Mode != InputMode.Drawing ? System.Windows.Input.Cursors.Arrow : app.Tool == Tool.Select ? System.Windows.Input.Cursors.SizeAll : System.Windows.Input.Cursors.Cross;
            Surface.InvalidateVisual(); app.BringToolbarForward();
        }
        public void SetFrozen(BitmapSource desktop, System.Drawing.Rectangle desktopBounds)
        {
            var r = Display.Bounds;
            var crop = new CroppedBitmap(desktop, new Int32Rect(r.X - desktopBounds.X, r.Y - desktopBounds.Y, r.Width, r.Height)); crop.Freeze(); FrozenImage = crop;
        }
    }
}
