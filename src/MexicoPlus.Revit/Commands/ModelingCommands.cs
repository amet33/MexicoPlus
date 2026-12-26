using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using Autodesk.Revit.UI;
using MexicoPlus.Core;
using MexicoPlus.Revit.Infrastructure;

namespace MexicoPlus.Revit.Commands
{
    internal static class Structure
    {
        public static List<FamilySymbol> Symbols(Document doc, BuiltInCategory category) =>
            new FilteredElementCollector(doc).OfCategory(category).OfClass(typeof(FamilySymbol)).Cast<FamilySymbol>()
                .OrderBy(s => s.FamilyName).ThenBy(s => s.Name).ToList();

        public static string Choices(IEnumerable<string> values) => string.Join("|", values.Select(v => v.Replace('|', ' '))) + "|";

        public static string Label(FamilySymbol s) => (s.FamilyName + " : " + s.Name).Replace('|', ' ');

        public static List<Level> Levels(Document doc) => Q.All<Level>(doc).OrderBy(l => l.Elevation).ToList();

        /// <summary>Intersections des axes droits, avec les noms des deux axes.</summary>
        public static List<(XYZ Point, string Name, long A, long B)> Intersections(Document doc)
        {
            var grids = Q.All<Grid>(doc).Where(g => g.Curve is Line).ToList();
            var result = new List<(XYZ, string, long, long)>();
            for (var i = 0; i < grids.Count; i++)
                for (var j = i + 1; j < grids.Count; j++)
                {
                    XYZ a = grids[i].Curve.GetEndPoint(0), b = grids[i].Curve.GetEndPoint(1);
                    XYZ c = grids[j].Curve.GetEndPoint(0), d = grids[j].Curve.GetEndPoint(1);
                    var p = Geometry2D.Intersect(a.X, a.Y, b.X, b.Y, c.X, c.Y, d.X, d.Y);
                    if (p != null) result.Add((new XYZ(p[0], p[1], 0), grids[i].Name + "/" + grids[j].Name, grids[i].Id.Value, grids[j].Id.Value));
                }
            return result;
        }

        public static FamilySymbol Pick(List<FamilySymbol> symbols, string label)
        {
            var symbol = symbols.FirstOrDefault(s => Label(s) == label);
            if (symbol == null) throw new ArgumentException("Aucune famille chargée : chargez-en une (Insérer, Charger la famille).");
            return symbol;
        }
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class ColumnsCommand : CommandBase
    {
        protected override Result Run(UIApplication app, Document doc)
        {
            var symbols = Structure.Symbols(doc, BuiltInCategory.OST_StructuralColumns);
            var levels = Structure.Levels(doc);
            var points = Structure.Intersections(doc);
            var levelNames = Structure.Choices(levels.Select(l => l.Name));
            FamilySymbol symbol = null; Level bottom = null, top = null;
            var ok = Ask.Form(app, "Poteaux aux intersections d'axes", v =>
            {
                symbol = Structure.Pick(symbols, v[0]);
                bottom = levels.FirstOrDefault(l => l.Name == v[1]);
                top = levels.FirstOrDefault(l => l.Name == v[2]);
                if (bottom == null || top == null || top.Elevation <= bottom.Elevation) throw new ArgumentException("Le niveau haut doit être au-dessus du niveau bas.");
                if (points.Count == 0) throw new ArgumentException("Aucune intersection d'axes droits.");
                return points.Select(p => "Poteau à l'intersection " + p.Name);
            }, ("Type de poteau", Structure.Choices(symbols.Select(Structure.Label))), ("Niveau bas", levelNames), ("Niveau haut", levelNames));
            if (ok == null) return Result.Cancelled;

            InTransaction(doc, "poteaux en série", () =>
            {
                if (!symbol.IsActive) symbol.Activate();
                foreach (var p in points)
                {
                    var column = doc.Create.NewFamilyInstance(new XYZ(p.Point.X, p.Point.Y, bottom.Elevation), symbol, bottom, StructuralType.Column);
                    column.get_Parameter(BuiltInParameter.FAMILY_TOP_LEVEL_PARAM)?.Set(top.Id);
                    column.get_Parameter(BuiltInParameter.FAMILY_TOP_LEVEL_OFFSET_PARAM)?.Set(0.0);
                    column.get_Parameter(BuiltInParameter.FAMILY_BASE_LEVEL_OFFSET_PARAM)?.Set(0.0);
                }
            });
            return Result.Succeeded;
        }
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class BeamsCommand : CommandBase
    {
        protected override Result Run(UIApplication app, Document doc)
        {
            var symbols = Structure.Symbols(doc, BuiltInCategory.OST_StructuralFraming);
            var levels = Structure.Levels(doc);
            var segments = new List<(XYZ A, XYZ B, string Name)>();
            foreach (var group in Structure.Intersections(doc)
                         .SelectMany(p => new[] { (Grid: p.A, p.Point, p.Name), (Grid: p.B, p.Point, p.Name) }).GroupBy(x => x.Grid))
            {
                var line = group.OrderBy(x => x.Point.X).ThenBy(x => x.Point.Y).ToList();
                for (var i = 1; i < line.Count; i++)
                    if (line[i - 1].Point.DistanceTo(line[i].Point) > Q.Feet(0.3))
                        segments.Add((line[i - 1].Point, line[i].Point, line[i - 1].Name + " à " + line[i].Name));
            }
            FamilySymbol symbol = null; Level level = null;
            var ok = Ask.Form(app, "Poutres le long des axes", v =>
            {
                symbol = Structure.Pick(symbols, v[0]);
                level = levels.FirstOrDefault(l => l.Name == v[1]);
                if (level == null || segments.Count == 0) throw new ArgumentException("Il faut un niveau et au moins deux intersections sur un axe.");
                return segments.Select(s => "Poutre " + s.Name);
            }, ("Type de poutre", Structure.Choices(symbols.Select(Structure.Label))), ("Niveau", Structure.Choices(levels.Select(l => l.Name))));
            if (ok == null) return Result.Cancelled;

            InTransaction(doc, "poutres en série", () =>
            {
                if (!symbol.IsActive) symbol.Activate();
                foreach (var s in segments)
                    doc.Create.NewFamilyInstance(Line.CreateBound(new XYZ(s.A.X, s.A.Y, level.Elevation), new XYZ(s.B.X, s.B.Y, level.Elevation)),
                        symbol, level, StructuralType.Beam);
            });
            return Result.Succeeded;
        }
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class FootingsCommand : CommandBase
    {
        protected override Result Run(UIApplication app, Document doc)
        {
            var symbols = Structure.Symbols(doc, BuiltInCategory.OST_StructuralFoundation)
                .Where(s => s.Family.FamilyPlacementType == FamilyPlacementType.OneLevelBased).ToList();
            var columns = Q.Of(doc, BuiltInCategory.OST_StructuralColumns).OfType<FamilyInstance>()
                .Where(c => c.Location is LocationPoint).ToList();
            var levels = Structure.Levels(doc);
            FamilySymbol symbol = null; Level level = null; var targets = new List<XYZ>();
            var ok = Ask.Form(app, "Semelles sous les poteaux", v =>
            {
                symbol = Structure.Pick(symbols, v[0]);
                level = levels.FirstOrDefault(l => l.Name == v[1]);
                if (level == null) throw new ArgumentException("Choisir un niveau.");
                var existing = Q.Of(doc, BuiltInCategory.OST_StructuralFoundation).Select(f => f.Location).OfType<LocationPoint>().Select(l => l.Point).ToList();
                targets = columns.Where(c => Q.Level(c) == level.Name).Select(c => ((LocationPoint)c.Location).Point)
                    .Where(p => !existing.Any(x => Math.Abs(x.X - p.X) < 0.1 && Math.Abs(x.Y - p.Y) < 0.1)).ToList();
                if (targets.Count == 0) throw new ArgumentException("Aucun poteau sans semelle dont la base est sur ce niveau.");
                return targets.Select((p, i) => "Semelle " + (i + 1) + " à (" + Q.Meters(p.X).ToString("0.00") + " ; " + Q.Meters(p.Y).ToString("0.00") + ")");
            }, ("Type de semelle", Structure.Choices(symbols.Select(Structure.Label))), ("Niveau de base des poteaux", Structure.Choices(levels.Select(l => l.Name))));
            if (ok == null) return Result.Cancelled;

            InTransaction(doc, "semelles", () =>
            {
                if (!symbol.IsActive) symbol.Activate();
                foreach (var p in targets)
                    doc.Create.NewFamilyInstance(new XYZ(p.X, p.Y, level.Elevation), symbol, level, StructuralType.Footing);
            });
            return Result.Succeeded;
        }
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class PlanViewsCommand : CommandBase
    {
        protected override Result Run(UIApplication app, Document doc)
        {
            var types = Q.All<ViewFamilyType>(doc).Where(t => t.ViewFamily == ViewFamily.FloorPlan ||
                t.ViewFamily == ViewFamily.StructuralPlan || t.ViewFamily == ViewFamily.CeilingPlan).ToList();
            var names = types.Select(t => t.Name.Replace('|', ' ')).ToList();
            var missing = new List<Level>(); ViewFamilyType type = null;
            var ok = Ask.Form(app, "Vues en plan par niveau", v =>
            {
                type = types.FirstOrDefault(t => t.Name.Replace('|', ' ') == v[0]);
                if (type == null) throw new ArgumentException("Choisir un type de vue.");
                var done = new HashSet<long>(Q.All<ViewPlan>(doc).Where(p => !p.IsTemplate && p.GetTypeId() == type.Id && p.GenLevel != null)
                    .Select(p => p.GenLevel.Id.Value));
                missing = Structure.Levels(doc).Where(l => !done.Contains(l.Id.Value)).ToList();
                return missing.Select(l => "Vue " + type.Name + " : " + l.Name);
            }, ("Type de vue", Structure.Choices(names)));
            if (ok == null) return Result.Cancelled;

            InTransaction(doc, "vues en plan", () => { foreach (var l in missing) ViewPlan.Create(doc, type.Id, l.Id); });
            return Result.Succeeded;
        }
    }
}
