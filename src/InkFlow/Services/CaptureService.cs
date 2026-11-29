using System;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using InkFlow.Core;
using Forms = System.Windows.Forms;

namespace InkFlow.Services
{
    public enum ExportKind { Annotations, Desktop, Combined }
    public static class CaptureService
    {
        private static System.Drawing.Rectangle Desktop()
        {
            var r = Forms.SystemInformation.VirtualScreen;
            if ((long)r.Width * r.Height > 100000000) throw new InvalidOperationException("Desktop export exceeds the 100 megapixel limit.");
            return r;
        }
        public static BitmapSource CaptureDesktop()
        {
            var r = Desktop();
            using (var bitmap = new System.Drawing.Bitmap(r.Width, r.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (var graphics = System.Drawing.Graphics.FromImage(bitmap)) graphics.CopyFromScreen(r.Location, System.Drawing.Point.Empty, r.Size, System.Drawing.CopyPixelOperation.SourceCopy);
                IntPtr handle = bitmap.GetHbitmap();
                try { var source = Imaging.CreateBitmapSourceFromHBitmap(handle, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); source.Freeze(); return source; }
                finally { Native.DeleteObject(handle); }
            }
        }
        public static BitmapSource FrozenDesktop(AppController app)
        {
            var r = Desktop(); var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
                foreach (var overlay in app.Overlays)
                {
                    var b = overlay.Display.Bounds;
                    dc.PushClip(new RectangleGeometry(new Rect(b.X - r.X, b.Y - r.Y, b.Width, b.Height)));
                    dc.DrawRectangle(Brushes.Black, null, new Rect(b.X - r.X, b.Y - r.Y, b.Width, b.Height));
                    if (overlay.FrozenImage != null) dc.DrawImage(overlay.FrozenImage, new Rect(b.X - r.X, b.Y - r.Y, b.Width * app.Zoom, b.Height * app.Zoom));
                    dc.Pop();
                }
            var image = new RenderTargetBitmap(r.Width, r.Height, 96, 96, PixelFormats.Pbgra32); image.Render(visual); image.Freeze(); return image;
        }
        public static BitmapSource Render(AppController app, BitmapSource background, bool annotations, bool whiteBackground)
        {
            var r = Desktop(); var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                if (whiteBackground) dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, r.Width, r.Height));
                if (background != null) dc.DrawImage(background, new Rect(0, 0, r.Width, r.Height));
                if (annotations)
                {
                    foreach (var overlay in app.Overlays)
                    {
                        var b = overlay.Display.Bounds;
                        dc.PushClip(new RectangleGeometry(new Rect(b.X - r.X, b.Y - r.Y, b.Width, b.Height)));
                        dc.PushTransform(new TranslateTransform(b.X - r.X, b.Y - r.Y));
                        dc.PushTransform(new ScaleTransform(app.Zoom, app.Zoom));
                        dc.PushTransform(new TranslateTransform(-b.X, -b.Y));
                        foreach (var annotation in app.VisibleItems) Renderer.Draw(dc, annotation);
                        dc.Pop(); dc.Pop(); dc.Pop(); dc.Pop();
                    }
                }
            }
            var target = new RenderTargetBitmap(r.Width, r.Height, 96, 96, PixelFormats.Pbgra32); target.Render(visual); target.Freeze(); return target;
        }
        public static void Save(string path, BitmapSource image, bool jpeg)
        {
            BitmapEncoder encoder = jpeg ? (BitmapEncoder)new JpegBitmapEncoder { QualityLevel = 95 } : new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            path = Path.GetFullPath(path); string directory = Path.GetDirectoryName(path); Directory.CreateDirectory(directory);
            string temp = Path.Combine(directory, ".inkflow-export-" + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write)) { encoder.Save(stream); stream.Flush(true); }
                AtomicFile.Commit(temp, path, true);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}
