using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MexicoPlus.Core
{
    /// <summary>Axe en mètres, dans le repère interne du projet.</summary>
    public sealed class GridSpec
    {
        public GridSpec(string name, double x1, double y1, double x2, double y2) { Name = name; X1 = x1; Y1 = y1; X2 = x2; Y2 = y2; }
        public string Name { get; }
        public double X1 { get; }
        public double Y1 { get; }
        public double X2 { get; }
        public double Y2 { get; }
    }

    public static class GridPlanner
    {
        /// <summary>Lit des entraxes tels que "4;4,5;3*5" (répétition avec *).</summary>
        public static IReadOnlyList<double> ParseSpacings(string text)
        {
            var result = new List<double>();
            foreach (var part in (text ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var bits = part.Split('*');
                if (bits.Length > 2) throw new ArgumentException("Entraxe invalide : " + part);
                var repeat = bits.Length == 2 ? Parsing.Integer(bits[0], "Répétition", 1, 100) : 1;
                var value = Parsing.Number(bits[bits.Length - 1], "Entraxe");
                if (value < 0.1 || value > 1000) throw new ArgumentException("Entraxe : entre 0,1 et 1000 m.");
                for (var i = 0; i < repeat; i++) result.Add(value);
            }
            if (result.Count == 0 || result.Count > 100) throw new ArgumentException("Saisir de 1 à 100 entraxes.");
            return result;
        }

        /// <summary>0 = A, 25 = Z, 26 = AA.</summary>
        public static string Letters(int index)
        {
            var s = "";
            for (var n = index + 1; n > 0; n = (n - 1) / 26)
                s = (char)('A' + (n - 1) % 26) + s;
            return s;
        }

        public static IReadOnlyList<GridSpec> Plan(IReadOnlyList<double> xSpacings, IReadOnlyList<double> ySpacings, double overhang)
        {
            if (overhang < 0 || overhang > 100) throw new ArgumentException("Débord : entre 0 et 100 m.");
            var xs = Positions(xSpacings);
            var ys = Positions(ySpacings);
            var width = xs[xs.Count - 1];
            var depth = ys[ys.Count - 1];
            var list = new List<GridSpec>();
            list.AddRange(xs.Select((x, i) => new GridSpec((i + 1).ToString(CultureInfo.InvariantCulture), x, -overhang, x, depth + overhang)));
            list.AddRange(ys.Select((y, i) => new GridSpec(Letters(i), -overhang, y, width + overhang, y)));
            return list;
        }

        private static List<double> Positions(IReadOnlyList<double> spacings)
        {
            var p = new List<double> { 0 };
            foreach (var s in spacings) p.Add(Math.Round(p[p.Count - 1] + s, 4));
            return p;
        }
    }
}
