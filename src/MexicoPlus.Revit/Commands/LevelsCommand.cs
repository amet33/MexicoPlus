using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using MexicoPlus.Core;
using MexicoPlus.Revit.Infrastructure;
using MexicoPlus.Revit.UI;

namespace MexicoPlus.Revit.Commands
{
    [Transaction(TransactionMode.Manual)]
    public sealed class LevelsCommand : CommandBase
    {
        protected override Result Run(UIApplication app, Document doc)
        {
            var existing = new FilteredElementCollector(doc).OfClass(typeof(Level)).Cast<Level>().ToList();
            IReadOnlyList<LevelSpec> plan = null;
            var window = new FormWindow("Génération des niveaux", app.MainWindowHandle, new[]
            {
                Field("Altitude de départ (m)", "0"), Field("Hauteur d'étage (m)", "3,20"),
                Field("Nombre de niveaux", "3"), Field("Premier indice", "1"), Field("Préfixe", "Niveau")
            }, v =>
            {
                plan = LevelPlanner.Plan(Parsing.Number(v[0], "Altitude"), Parsing.Number(v[1], "Hauteur"),
                    Parsing.Integer(v[2], "Nombre", 1, 200), Parsing.Integer(v[3], "Indice", 0, 999), v[4]);
                foreach (var spec in plan)
                {
                    if (existing.Any(l => string.Equals(l.Name, spec.Name, StringComparison.OrdinalIgnoreCase)))
                        throw new ArgumentException("Le niveau « " + spec.Name + " » existe déjà.");
                    if (existing.Any(l => Math.Abs(l.Elevation - Feet(spec.ElevationMeters)) < Feet(0.001)))
                        throw new ArgumentException("Un niveau existe déjà à " + spec.ElevationMeters + " m.");
                }
                return plan.Select(s => s.Name + "  à  " + s.ElevationMeters.ToString("0.000") + " m");
            });
            if (window.ShowDialog() != true) return Result.Cancelled;

            InTransaction(doc, "niveaux", () =>
            {
                foreach (var spec in plan)
                    Level.Create(doc, Feet(spec.ElevationMeters)).Name = spec.Name;
            });
            return Result.Succeeded;
        }

        private static KeyValuePair<string, string> Field(string label, string value) => new KeyValuePair<string, string>(label, value);
        private static double Feet(double meters) => UnitUtils.ConvertToInternalUnits(meters, UnitTypeId.Meters);
    }
}
