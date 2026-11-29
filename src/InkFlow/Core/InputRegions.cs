using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace InkFlow.Core
{
    public static class InputRegions
    {
        public static Geometry DrawingClip(Rect area, IEnumerable<Rect> regions, Point origin, DpiScale dpi)
        {
            Geometry clip = new RectangleGeometry(area);
            foreach (var region in regions)
            {
                if (region.IsEmpty) continue;
                var local = new Rect((region.X - origin.X) / dpi.DpiScaleX, (region.Y - origin.Y) / dpi.DpiScaleY, region.Width / dpi.DpiScaleX, region.Height / dpi.DpiScaleY);
                clip = new CombinedGeometry(GeometryCombineMode.Exclude, clip, new RectangleGeometry(local));
            }
            return clip;
        }
        public static bool Crosses(IEnumerable<Rect> regions, Point from, Point to, double padding = 0)
        {
            foreach (var region in regions)
            {
                if (region.IsEmpty) continue;
                var area = region; area.Inflate(padding, padding);
                double enter = 0, leave = 1;
                if (ClipAxis(from.X, to.X - from.X, area.Left, area.Right, ref enter, ref leave) &&
                    ClipAxis(from.Y, to.Y - from.Y, area.Top, area.Bottom, ref enter, ref leave)) return true;
            }
            return false;
        }
        private static bool ClipAxis(double start, double delta, double low, double high, ref double enter, ref double leave)
        {
            if (Math.Abs(delta) < 1e-12) return start >= low && start <= high;
            double first = (low - start) / delta, last = (high - start) / delta;
            enter = Math.Max(enter, Math.Min(first, last)); leave = Math.Min(leave, Math.Max(first, last));
            return enter <= leave;
        }
    }
}
