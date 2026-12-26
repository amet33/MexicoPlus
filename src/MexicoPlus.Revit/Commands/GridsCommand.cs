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
    public sealed class GridsCommand : CommandBase
    {
        protected override Result Run(UIApplication app, Document doc)
        {
            var names = new HashSet<string>(new FilteredElementCollector(doc).OfClass(typeof(Grid)).Select(g => g.Name),
                StringComparer.OrdinalIgnoreCase);
            IReadOnlyList<GridSpec> plan = null;
            var window = new FormWindow("Génération des axes", app.MainWindowHandle, new[]
            {
                Field("Entraxes en X (m), ex. 4;3*5", "3*5"), Field("Entraxes en Y (m)", "2*4"), Field("Débord (m)", "1,5")
            }, v =>
            {
                plan = GridPlanner.Plan(GridPlanner.ParseSpacings(v[0]), GridPlanner.ParseSpacings(v[1]), Parsing.Number(v[2], "Débord"));
                var duplicate = plan.FirstOrDefault(g => names.Contains(g.Name));
                if (duplicate != null) throw new ArgumentException("L'axe « " + duplicate.Name + " » existe déjà.");
                return plan.Select(g => "Axe " + g.Name + "  (" + g.X1 + " ; " + g.Y1 + ") à (" + g.X2 + " ; " + g.Y2 + ")");
            });
            if (window.ShowDialog() != true) return Result.Cancelled;

            InTransaction(doc, "axes", () =>
            {
                foreach (var spec in plan)
                    Grid.Create(doc, Line.CreateBound(Point(spec.X1, spec.Y1), Point(spec.X2, spec.Y2))).Name = spec.Name;
            });
            return Result.Succeeded;
        }

        private static KeyValuePair<string, string> Field(string label, string value) => new KeyValuePair<string, string>(label, value);
        private static XYZ Point(double x, double y) => new XYZ(
            UnitUtils.ConvertToInternalUnits(x, UnitTypeId.Meters), UnitUtils.ConvertToInternalUnits(y, UnitTypeId.Meters), 0);
    }
}
