using System;

namespace MexicoPlus.Core
{
    public static class Geometry2D
    {
        /// <summary>Intersection des segments AB et CD, extrémités comprises ; null sinon.</summary>
        public static double[] Intersect(double ax, double ay, double bx, double by, double cx, double cy, double dx, double dy)
        {
            var d = (bx - ax) * (dy - cy) - (by - ay) * (dx - cx);
            if (Math.Abs(d) < 1e-9) return null;
            var t = ((cx - ax) * (dy - cy) - (cy - ay) * (dx - cx)) / d;
            var u = ((cx - ax) * (by - ay) - (cy - ay) * (bx - ax)) / d;
            if (t < -1e-9 || t > 1 + 1e-9 || u < -1e-9 || u > 1 + 1e-9) return null;
            return new[] { ax + t * (bx - ax), ay + t * (by - ay) };
        }
    }
}
