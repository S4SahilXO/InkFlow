using System;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using InkFlow.Models;

namespace InkFlow.Core
{
    public static class Renderer
    {
        private static readonly ConditionalWeakTable<Annotation, DrawingGroup> cache = new ConditionalWeakTable<Annotation, DrawingGroup>();
        public static void Draw(DrawingContext dc, Annotation annotation, bool preview = false)
        {
            dc.DrawDrawing(preview ? Create(annotation) : cache.GetValue(annotation, Create));
        }
        public static bool IsInk(Tool tool) => tool <= Tool.Laser;
        public static DrawingGroup Create(Annotation a)
        {
            var group = new DrawingGroup { Opacity = a.Opacity };
            var brush = new SolidColorBrush(ColorsEx.Parse(a.Color)); brush.Freeze();
            using (var dc = group.Open())
            {
                if (a.Points.Count == 0) return group;
                if (IsInk(a.Tool))
                {
                    ToStroke(a).Draw(dc);
                }
                else if (a.Tool == Tool.Text)
                {
                    var r = a.Bounds;
                    dc.PushClip(new RectangleGeometry(r));
                    if (a.TextBackground) dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(220, 24, 27, 35)), null, r, 5, 5);
                    var text = FormatText(a, brush); text.MaxTextHeight = Math.Max(1, r.Height - 8);
                    dc.DrawText(text, new Point(r.X + 6, r.Y + 4)); dc.Pop();
                }
                else
                {
                    var pen = new Pen(brush, a.Width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
                    var geometry = ShapeGeometry(a);
                    dc.DrawGeometry(a.Fill ? brush : null, pen, geometry);
                }
            }
            if (group.CanFreeze) group.Freeze();
            return group;
        }
        public static Stroke ToStroke(Annotation a) => new Stroke(new StylusPointCollection(a.Points.Select(p => new StylusPoint(p.X, p.Y, p.Pressure))), new DrawingAttributes
        {
            Color = ColorsEx.Parse(a.Color), Width = a.Width, Height = a.Width, FitToCurve = true, IgnorePressure = false,
            StylusTip = a.Tool == Tool.Highlighter || a.Tool == Tool.Marker ? StylusTip.Rectangle : StylusTip.Ellipse
        });
        internal static FormattedText FormatText(Annotation a, Brush brush)
        {
            var text = new FormattedText(a.Text ?? "", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                new Typeface(new FontFamily(a.FontFamily), a.Italic ? FontStyles.Italic : FontStyles.Normal, a.Bold ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal), a.FontSize, brush, 1);
            text.MaxTextWidth = Math.Max(1, a.TextWidth - 12);
            if (a.Underline) text.SetTextDecorations(TextDecorations.Underline);
            return text;
        }
        public static Geometry ShapeGeometry(Annotation a)
        {
            var p = a.Points[0].Point; var q = a.Points[a.Points.Count - 1].Point;
            var rect = new Rect(p, q);
            if (a.Tool == Tool.Rectangle) return new RectangleGeometry(rect);
            if (a.Tool == Tool.Circle || a.Tool == Tool.Ellipse) return new EllipseGeometry(rect);
            var geometry = new StreamGeometry();
            using (var path = geometry.Open())
            {
                if (a.Tool == Tool.Triangle)
                {
                    path.BeginFigure(new Point(rect.X + rect.Width / 2, rect.Y), true, true);
                    path.LineTo(rect.BottomRight, true, false); path.LineTo(rect.BottomLeft, true, false);
                }
                else
                {
                    path.BeginFigure(p, false, false); path.LineTo(q, true, false);
                    if (a.Tool == Tool.Arrow)
                    {
                        Vector v = p - q;
                        if (v.Length > .01)
                        {
                            double head = Math.Min(v.Length * .8, Math.Max(12, a.Width * 4));
                            v.Normalize(); v *= head;
                            Vector perpendicular = new Vector(-v.Y, v.X) * .5;
                            path.BeginFigure(q + v + perpendicular, false, false); path.LineTo(q, true, false); path.LineTo(q + v - perpendicular, true, false);
                        }
                    }
                }
            }
            geometry.Freeze(); return geometry;
        }
        public static bool Hit(Annotation a, Point point, double radius)
        {
            var bounds = a.Bounds; bounds.Inflate(radius, radius);
            if (!bounds.Contains(point)) return false;
            if (a.Tool == Tool.Text) return true;
            if (IsInk(a.Tool))
                return ToStroke(a).HitTest(point, Math.Max(1, radius * 2));
            var geometry = ShapeGeometry(a);
            return (a.Fill && geometry.FillContains(point)) || geometry.StrokeContains(new Pen(Brushes.Black, Math.Max(a.Width, radius * 2)), point);
        }
        public static Point Constrain(Point start, Point end, Tool tool, bool shift)
        {
            if (tool == Tool.Circle || (shift && (tool == Tool.Rectangle || tool == Tool.Ellipse || tool == Tool.Triangle)))
            {
                double size = Math.Max(Math.Abs(end.X - start.X), Math.Abs(end.Y - start.Y));
                return new Point(start.X + (end.X < start.X ? -size : size), start.Y + (end.Y < start.Y ? -size : size));
            }
            if (shift && (tool == Tool.Line || tool == Tool.Arrow))
            {
                Vector v = end - start; double angle = Math.Round(Math.Atan2(v.Y, v.X) / (Math.PI / 4)) * Math.PI / 4;
                return new Point(start.X + Math.Cos(angle) * v.Length, start.Y + Math.Sin(angle) * v.Length);
            }
            return end;
        }
    }
}
