using System;
using System.Collections.Generic;

namespace MexicoPlus.Core
{
    public sealed class LevelSpec
    {
        public LevelSpec(string name, double elevationMeters) { Name = name; ElevationMeters = elevationMeters; }
        public string Name { get; }
        public double ElevationMeters { get; }
    }

    public static class LevelPlanner
    {
        public static IReadOnlyList<LevelSpec> Plan(double baseElevation, double floorHeight, int count, int startIndex, string prefix)
        {
            if (floorHeight <= 0 || floorHeight > 20) throw new ArgumentException("Hauteur d'étage : valeur entre 0 et 20 m.");
            if (count < 1 || count > 200) throw new ArgumentException("Nombre de niveaux : entre 1 et 200.");
            if (string.IsNullOrWhiteSpace(prefix)) throw new ArgumentException("Préfixe obligatoire.");
            var list = new List<LevelSpec>(count);
            for (var i = 0; i < count; i++)
                list.Add(new LevelSpec(prefix.Trim() + " " + (startIndex + i).ToString("00"),
                                       Math.Round(baseElevation + i * floorHeight, 4)));
            return list;
        }
    }
}
