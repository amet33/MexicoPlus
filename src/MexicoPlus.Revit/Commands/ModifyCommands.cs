using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using MexicoPlus.Core;
using MexicoPlus.Revit.Infrastructure;

namespace MexicoPlus.Revit.Commands
{
    internal static class Selection
    {
        public static List<Element> Current(UIApplication app, Document doc)
        {
            var list = app.ActiveUIDocument.Selection.GetElementIds().Select(doc.GetElement).Where(e => e?.Category != null).ToList();
            if (list.Count == 0) TaskDialog.Show("MEXICO PLUS", "Sélectionnez d'abord des éléments dans le modèle.");
            return list;
        }

        public static XYZ Position(Element e)
        {
            if (e.Location is LocationPoint p) return p.Point;
            if (e.Location is LocationCurve c && c.Curve.IsBound) return c.Curve.Evaluate(0.5, true);
            var box = e.get_BoundingBox(null);
            return box == null ? XYZ.Zero : (box.Min + box.Max) / 2;
        }
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class AutoMarkCommand : CommandBase
    {
        protected override Result Run(UIApplication app, Document doc)
        {
            var items = Selection.Current(app, doc);
            if (items.Count == 0) return Result.Cancelled;
            var plan = new List<(Element Element, string Mark)>();
            var ok = Ask.Form(app, "Repérage automatique", v =>
            {
                var start = Parsing.Integer(v[1], "Premier numéro", 0, 99999);
                // Ordre : niveau, puis de haut en bas et de gauche à droite (rangées de 1 m).
                plan = items.OrderBy(Q.Level).ThenByDescending(e => Math.Round(Q.Meters(Selection.Position(e).Y)))
                    .ThenBy(e => Selection.Position(e).X)
                    .Select((e, i) => (e, v[0].Trim() + (start + i).ToString("00"))).ToList();
                return plan.Select(p => p.Element.Category.Name + " " + Q.Type(p.Element) + " : " + p.Mark);
            }, ("Préfixe", "P"), ("Premier numéro", "1"));
            if (ok == null) return Result.Cancelled;

            InTransaction(doc, "repérage", () =>
            {
                foreach (var p in plan) p.Element.get_Parameter(BuiltInParameter.ALL_MODEL_MARK)?.Set(p.Mark);
            });
            return Result.Succeeded;
        }
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class SetParameterCommand : CommandBase
    {
        protected override Result Run(UIApplication app, Document doc)
        {
            var items = Selection.Current(app, doc);
            if (items.Count == 0) return Result.Cancelled;
            var targets = new List<Parameter>();
            var ok = Ask.Form(app, "Paramètre en masse", v =>
            {
                targets = items.Select(e => e.LookupParameter(v[0].Trim()))
                    .Where(p => p != null && !p.IsReadOnly && p.StorageType == StorageType.String).ToList();
                if (targets.Count == 0) throw new ArgumentException("Aucun paramètre texte modifiable de ce nom dans la sélection.");
                return new[] { targets.Count + " élément(s) sur " + items.Count + " recevront « " + v[1] + " » dans " + v[0].Trim() };
            }, ("Nom du paramètre texte", "Commentaires"), ("Valeur", ""));
            if (ok == null) return Result.Cancelled;

            InTransaction(doc, "paramètre en masse", () => { foreach (var p in targets) p.Set(ok[1]); });
            return Result.Succeeded;
        }
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class SimilarCommand : CommandBase
    {
        protected override Result Run(UIApplication app, Document doc)
        {
            var items = Selection.Current(app, doc);
            if (items.Count == 0) return Result.Cancelled;
            var types = new HashSet<long>(items.Select(e => e.GetTypeId().Value).Where(i => i > 0));
            var ids = new FilteredElementCollector(doc).WhereElementIsNotElementType()
                .Where(e => types.Contains(e.GetTypeId().Value)).Select(e => e.Id).ToList();
            app.ActiveUIDocument.Selection.SetElementIds(ids);
            TaskDialog.Show("MEXICO PLUS", ids.Count + " élément(s) de même type sélectionné(s).");
            return Result.Succeeded;
        }
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class SelectionSumCommand : ReportCommand
    {
        protected override ReportTable Build(UIApplication app, Document doc)
        {
            var items = Selection.Current(app, doc);
            if (items.Count == 0) return null;
            var table = new ReportTable("Cumul de la sélection", "Catégorie", "Type", "Nombre", "Longueur (m)", "Surface (m²)", "Volume (m³)");
            foreach (var g in items.GroupBy(e => new { Category = e.Category.Name, Type = Q.Type(e) }))
                table.Add(g.Select(e => e.Id.Value), g.Key.Category, g.Key.Type, g.Count(), g.Sum(Q.Length), g.Sum(Q.Area), g.Sum(Q.Volume));
            table.Add(items.Select(e => e.Id.Value), "TOTAL", "", items.Count, items.Sum(Q.Length), items.Sum(Q.Area), items.Sum(Q.Volume));
            return table;
        }
    }

    public abstract class ViewActionCommand : CommandBase
    {
        protected abstract void Apply(UIApplication app, Document doc, View view);

        protected override Result Run(UIApplication app, Document doc)
        {
            InTransaction(doc, "affichage", () => Apply(app, doc, doc.ActiveView));
            return Result.Succeeded;
        }
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class IsolateStructureCommand : ViewActionCommand
    {
        protected override void Apply(UIApplication app, Document doc, View view)
        {
            var categories = Sets.Concrete.Select(c => new ElementId(c)).ToList();
            view.IsolateCategoriesTemporary(categories);
        }
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class ResetViewCommand : ViewActionCommand
    {
        protected override void Apply(UIApplication app, Document doc, View view) =>
            view.DisableTemporaryViewMode(TemporaryViewMode.TemporaryHideIsolate);
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class SectionBoxCommand : ViewActionCommand
    {
        protected override void Apply(UIApplication app, Document doc, View view)
        {
            var boxes = app.ActiveUIDocument.Selection.GetElementIds().Select(i => doc.GetElement(i)?.get_BoundingBox(null)).Where(b => b != null).ToList();
            if (!(view is View3D view3D) || boxes.Count == 0)
                throw new InvalidOperationException("Sélectionnez des éléments dans une vue 3D.");
            var margin = Q.Feet(0.5);
            view3D.SetSectionBox(new BoundingBoxXYZ
            {
                Min = new XYZ(boxes.Min(b => b.Min.X) - margin, boxes.Min(b => b.Min.Y) - margin, boxes.Min(b => b.Min.Z) - margin),
                Max = new XYZ(boxes.Max(b => b.Max.X) + margin, boxes.Max(b => b.Max.Y) + margin, boxes.Max(b => b.Max.Z) + margin)
            });
        }
    }
}
