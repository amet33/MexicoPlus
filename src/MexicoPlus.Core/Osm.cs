using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace MexicoPlus.Core
{
    public sealed class Building
    {
        public Building(List<double[]> footprint, double height) { Footprint = footprint; Height = height; }
        /// <summary>Contour ouvert [x, y] en mètres autour du centre du fichier.</summary>
        public List<double[]> Footprint { get; }
        public double Height { get; }
    }

    /// <summary>Lecture hors ligne d'un fichier .osm (bâtiments simples ; relations multipolygones ignorées).</summary>
    public static class OsmReader
    {
        public static IReadOnlyList<Building> Read(Stream stream, double defaultHeight, double radius)
        {
            if (defaultHeight <= 0 || defaultHeight > 300) throw new ArgumentException("Hauteur par défaut : entre 0 et 300 m.");
            if (radius <= 0 || radius > 5000) throw new ArgumentException("Rayon : entre 0 et 5000 m.");
            XDocument xml;
            try { xml = XDocument.Load(stream); }
            catch (XmlException) { throw new ArgumentException("Fichier .osm illisible."); }

            var nodes = new Dictionary<string, double[]>();
            foreach (var n in xml.Root.Elements("node"))
                nodes[(string)n.Attribute("id") ?? ""] = new[]
                { Parsing.Number((string)n.Attribute("lon"), "Longitude"), Parsing.Number((string)n.Attribute("lat"), "Latitude") };
            if (nodes.Count == 0) throw new ArgumentException("Le fichier ne contient aucun point.");
            var lon0 = (nodes.Values.Min(p => p[0]) + nodes.Values.Max(p => p[0])) / 2;
            var lat0 = (nodes.Values.Min(p => p[1]) + nodes.Values.Max(p => p[1])) / 2;
            const double metersPerDegree = 111320;
            var cos = Math.Cos(lat0 * Math.PI / 180);

            var result = new List<Building>();
            foreach (var way in xml.Root.Elements("way"))
            {
                var tags = new Dictionary<string, string>();
                foreach (var t in way.Elements("tag")) tags[(string)t.Attribute("k") ?? ""] = (string)t.Attribute("v") ?? "";
                if (!tags.ContainsKey("building")) continue;
                var refs = way.Elements("nd").Select(x => (string)x.Attribute("ref") ?? "").ToList();
                if (refs.Count < 4 || refs[0] != refs[refs.Count - 1] || refs.Any(r => !nodes.ContainsKey(r))) continue;
                var points = new List<double[]>();
                foreach (var r in refs.Take(refs.Count - 1))
                {
                    var p = new[] { (nodes[r][0] - lon0) * metersPerDegree * cos, (nodes[r][1] - lat0) * metersPerDegree };
                    if (points.Count == 0 || Distance(points[points.Count - 1], p) > 0.1) points.Add(p);
                }
                if (points.Count > 1 && Distance(points[0], points[points.Count - 1]) <= 0.1) points.RemoveAt(points.Count - 1);
                if (points.Count < 3 || points.Any(p => Distance(p, new double[] { 0, 0 }) > radius)) continue;
                result.Add(new Building(points, Height(tags, defaultHeight)));
            }
            return result;
        }

        private static double Height(Dictionary<string, string> tags, double fallback)
        {
            if (Positive(tags, "height", out var h)) return Math.Min(h, 900);
            if (Positive(tags, "building:levels", out var levels)) return Math.Min(levels * 3.0, 900);
            return fallback;
        }

        private static bool Positive(Dictionary<string, string> tags, string key, out double value)
        {
            value = 0;
            return tags.TryGetValue(key, out var text) &&
                   double.TryParse(text.Replace("m", "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
                   value > 0;
        }

        private static double Distance(double[] a, double[] b) => Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1]));
    }
}
