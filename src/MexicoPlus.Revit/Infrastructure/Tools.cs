using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using MexicoPlus.Core;
using MexicoPlus.Revit.UI;

namespace MexicoPlus.Revit.Infrastructure
{
    /// <summary>Outil qui produit un tableau interactif.</summary>
    public abstract class ReportCommand : CommandBase
    {
        /// <summary>Retourne null si l'utilisateur annule.</summary>
        protected abstract ReportTable Build(UIApplication app, Document doc);

        protected override Result Run(UIApplication app, Document doc)
        {
            var table = Build(app, doc);
            if (table == null) return Result.Cancelled;
            if (table.Rows.Count == 0)
            {
                TaskDialog.Show("MEXICO PLUS", table.Title + " : aucun résultat.");
                return Result.Succeeded;
            }
            var window = new TableWindow(table, app.MainWindowHandle);
            if (window.ShowDialog() != true) return Result.Succeeded;

            var ids = window.SelectedIds.Select(i => new ElementId(i)).Where(i => doc.GetElement(i) != null).ToList();
            if (ids.Count == 0) return Result.Succeeded;
            var ui = app.ActiveUIDocument;
            if (window.Action == TableAction.Select)
            {
                ui.Selection.SetElementIds(ids);
                var shown = ids.Where(i => !(doc.GetElement(i) is View)).ToList();
                if (shown.Count > 0) ui.ShowElements(shown);
            }
            else
            {
                var view = doc.ActiveView;
                var visible = ids.Where(i => doc.GetElement(i).Category != null && !(doc.GetElement(i) is View)).ToList();
                if (visible.Count > 0 && view.CanUseTemporaryVisibilityModes())
                    InTransaction(doc, "isoler", () => view.IsolateElementsTemporary(visible));
                else TaskDialog.Show("MEXICO PLUS", "Isolement impossible dans la vue active.");
            }
            return Result.Succeeded;
        }
    }

    internal static class Q
    {
        public static List<Element> Of(Document doc, params BuiltInCategory[] categories) =>
            categories.SelectMany(c => new FilteredElementCollector(doc).OfCategory(c).WhereElementIsNotElementType()).ToList();

        public static List<T> All<T>(Document doc) where T : Element =>
            new FilteredElementCollector(doc).OfClass(typeof(T)).Cast<T>().ToList();

        public static long[] Id(Element e) => new[] { e.Id.Value };

        public static string Type(Element e) => (e.Document.GetElement(e.GetTypeId()) as ElementType)?.Name ?? e.Name;

        public static string Family(Element e) => (e.Document.GetElement(e.GetTypeId()) as ElementType)?.FamilyName ?? "";

        public static string Level(Element e)
        {
            var id = e.LevelId;
            foreach (var p in new[] { BuiltInParameter.INSTANCE_REFERENCE_LEVEL_PARAM, BuiltInParameter.FAMILY_BASE_LEVEL_PARAM,
                                      BuiltInParameter.SCHEDULE_LEVEL_PARAM, BuiltInParameter.RBS_START_LEVEL_PARAM })
            {
                if (id != ElementId.InvalidElementId) break;
                id = e.get_Parameter(p)?.AsElementId() ?? ElementId.InvalidElementId;
            }
            return (e.Document.GetElement(id) as Level)?.Name ?? "(sans niveau)";
        }

        public static string Text(Element e, BuiltInParameter p)
        {
            var value = e.get_Parameter(p);
            return value == null ? "" : value.AsString() ?? value.AsValueString() ?? "";
        }

        public static double Meters(double feet) => UnitUtils.ConvertFromInternalUnits(feet, UnitTypeId.Meters);
        public static double Feet(double meters) => UnitUtils.ConvertToInternalUnits(meters, UnitTypeId.Meters);

        private static double Value(Element e, BuiltInParameter p, ForgeTypeId unit)
        {
            var value = e.get_Parameter(p);
            return value != null && value.HasValue && value.StorageType == StorageType.Double
                ? UnitUtils.ConvertFromInternalUnits(value.AsDouble(), unit) : 0;
        }

        public static double Area(Element e) => Value(e, BuiltInParameter.HOST_AREA_COMPUTED, UnitTypeId.SquareMeters);

        public static double Volume(Element e)
        {
            var v = Value(e, BuiltInParameter.HOST_VOLUME_COMPUTED, UnitTypeId.CubicMeters);
            if (v > 0) return v;
            return UnitUtils.ConvertFromInternalUnits(Solids(e).Sum(s => s.Volume), UnitTypeId.CubicMeters);
        }

        public static double Length(Element e)
        {
            var v = Value(e, BuiltInParameter.CURVE_ELEM_LENGTH, UnitTypeId.Meters);
            if (v > 0) return v;
            v = Value(e, BuiltInParameter.INSTANCE_LENGTH_PARAM, UnitTypeId.Meters);
            if (v > 0) return v;
            return e.Location is LocationCurve c ? Meters(c.Curve.Length) : 0;
        }

        public static IEnumerable<Solid> Solids(Element e) => Solids(e.get_Geometry(new Options()));

        private static IEnumerable<Solid> Solids(GeometryElement geometry)
        {
            if (geometry == null) yield break;
            foreach (var item in geometry)
            {
                if (item is Solid s && s.Volume > 1e-9) yield return s;
                else if (item is GeometryInstance i)
                    foreach (var child in Solids(i.GetInstanceGeometry())) yield return child;
            }
        }
    }
}
