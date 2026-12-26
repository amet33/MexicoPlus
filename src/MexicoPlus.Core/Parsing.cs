using System;
using System.Globalization;

namespace MexicoPlus.Core
{
    /// <summary>Lecture des saisies utilisateur (virgule ou point décimal).</summary>
    public static class Parsing
    {
        public static double Number(string text, string field)
        {
            var s = (text ?? "").Trim().Replace(',', '.');
            if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)
                || double.IsNaN(v) || double.IsInfinity(v))
                throw new ArgumentException(field + " : nombre invalide.");
            return v;
        }

        public static int Integer(string text, string field, int min, int max)
        {
            if (!int.TryParse((text ?? "").Trim(), out var v) || v < min || v > max)
                throw new ArgumentException(field + " : entier attendu entre " + min + " et " + max + ".");
            return v;
        }
    }
}
