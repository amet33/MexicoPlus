using System;
using System.Collections.Generic;
using System.IO;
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
    public sealed class OsmImportCommand : CommandBase
    {
        protected override Result Run(UIApplication app, Document doc)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "OpenStreetMap (*.osm)|*.osm" };
            if (dialog.ShowDialog() != true) return Result.Cancelled;

            IReadOnlyList<Building> plan = null;
            var window = new FormWindow("Contexte urbain (OpenStreetMap)", app.MainWindowHandle, new[]
            {
                new KeyValuePair<string, string>("Hauteur par défaut (m)", "6"),
                new KeyValuePair<string, string>("Rayon autour du centre (m)", "500")
            }, v =>
            {
                using (var stream = File.OpenRead(dialog.FileName))
                    plan = OsmReader.Read(stream, Parsing.Number(v[0], "Hauteur"), Parsing.Number(v[1], "Rayon"));
                if (plan.Count == 0) throw new ArgumentException("Aucun bâtiment exploitable dans ce rayon.");
                return new[] { plan.Count + " bâtiments à créer" }
                    .Concat(plan.Select((b, i) => "Bâtiment " + (i + 1) + " : hauteur " + b.Height.ToString("0.0") + " m"));
            });
            if (window.ShowDialog() != true) return Result.Cancelled;

            var skipped = 0;
            InTransaction(doc, "contexte urbain", () =>
            {
                foreach (var building in plan)
                {
                    try
                    {
                        var points = building.Footprint.Select(p => new XYZ(Feet(p[0]), Feet(p[1]), 0)).ToList();
                        var curves = points.Select((p, i) => (Curve)Line.CreateBound(p, points[(i + 1) % points.Count])).ToList();
                        var solid = GeometryCreationUtilities.CreateExtrusionGeometry(
                            new List<CurveLoop> { CurveLoop.Create(curves) }, XYZ.BasisZ, Feet(building.Height));
                        var shape = DirectShape.CreateElement(doc, new ElementId(BuiltInCategory.OST_GenericModel));
                        shape.Name = "Contexte OSM";
                        shape.SetShape(new List<GeometryObject> { solid });
                    }
                    catch (Autodesk.Revit.Exceptions.ApplicationException ex)
                    {
                        skipped++;
                        Log.Write("Bâtiment OSM ignoré : " + ex.Message);
                    }
                }
            });
            TaskDialog.Show("MEXICO PLUS", (plan.Count - skipped) + " bâtiments créés, " + skipped +
                " ignorés.\nDonnées © les contributeurs OpenStreetMap (licence ODbL).");
            return Result.Succeeded;
        }

        private static double Feet(double meters) => UnitUtils.ConvertToInternalUnits(meters, UnitTypeId.Meters);
    }
}
