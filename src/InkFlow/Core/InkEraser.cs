using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Ink;
using InkFlow.Models;

namespace InkFlow.Core
{
    public static class InkEraser
    {
        // WPF splits the actual vector stroke; no background-colored covering strokes are added.
        public static List<Annotation> Erase(Annotation annotation, Point from, Point to, double radius)
        {
            if (!Renderer.IsInk(annotation.Tool)) return new List<Annotation> { annotation };
            var stroke = Renderer.ToStroke(annotation);
            var path = new[] { from, to }; var tip = new EllipseStylusShape(radius * 2, radius * 2);
            if (!stroke.HitTest(path, tip)) return new List<Annotation> { annotation };
            return stroke.GetEraseResult(path, tip).Select(part =>
            {
                var result = annotation.Clone();
                result.Points = part.StylusPoints.Select(p => new InkPoint(p.X, p.Y, p.PressureFactor)).ToList();
                return result;
            }).ToList();
        }
    }
}
