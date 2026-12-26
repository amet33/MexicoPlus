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
    internal static class Sets
    {
        public static readonly BuiltInCategory[] Concrete =
        { BuiltInCategory.OST_StructuralFoundation, BuiltInCategory.OST_StructuralColumns, BuiltInCategory.OST_StructuralFraming, BuiltInCategory.OST_Floors };

        public static readonly BuiltInCategory[] Measured =
        {
            BuiltInCategory.OST_StructuralFoundation, BuiltInCategory.OST_StructuralColumns, BuiltInCategory.OST_StructuralFraming,
            BuiltInCategory.OST_Floors, BuiltInCategory.OST_Walls, BuiltInCategory.OST_Roofs, BuiltInCategory.OST_Ceilings,
            BuiltInCategory.OST_Doors, BuiltInCategory.OST_Windows, BuiltInCategory.OST_Stairs
        };
    }

    /// <summary>Cumul par niveau, catégorie et type.</summary>
    public abstract class GroupedQuantityCommand : ReportCommand
    {
        protected ReportTable Grouped(Document doc, string title, BuiltInCategory[] categories, bool byLevel)
        {
            var table = new ReportTable(title, "Niveau", "Catégorie", "Type", "Nombre", "Longueur (m)", "Surface (m²)", "Volume (m³)");
            var groups = Q.Of(doc, categories)
                .GroupBy(e => new { Level = byLevel ? Q.Level(e) : "Tous", Category = e.Category?.Name ?? "", Type = Q.Type(e) })
                .OrderBy(g => g.Key.Level).ThenBy(g => g.Key.Category).ThenBy(g => g.Key.Type);
            foreach (var g in groups)
                table.Add(g.Select(e => e.Id.Value), g.Key.Level, g.Key.Category, g.Key.Type, g.Count(),
                    g.Sum(Q.Length), g.Sum(Q.Area), g.Sum(Q.Volume));
            return table;
        }
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class QuantitiesByLevelCommand : GroupedQuantityCommand
    { protected override ReportTable Build(UIApplication app, Document doc) => Grouped(doc, "Quantités par niveau", Sets.Measured, true); }

    [Transaction(TransactionMode.Manual)]
    public sealed class QuantitiesByTypeCommand : GroupedQuantityCommand
    { protected override ReportTable Build(UIApplication app, Document doc) => Grouped(doc, "Quantités par type", Sets.Measured, false); }

    [Transaction(TransactionMode.Manual)]
    public sealed class ConcreteCommand : GroupedQuantityCommand
    { protected override ReportTable Build(UIApplication app, Document doc) => Grouped(doc, "Volumes de béton (structure)", Sets.Concrete, true); }

    [Transaction(TransactionMode.Manual)]
    public sealed class FormworkCommand : ReportCommand
    {
        protected override ReportTable Build(UIApplication app, Document doc)
        {
            var table = new ReportTable("Coffrage estimatif (contacts non déduits)", "Niveau", "Catégorie", "Type", "Faces latérales (m²)", "Sous-faces (m²)", "Total (m²)");
            var categories = new[] { BuiltInCategory.OST_StructuralColumns, BuiltInCategory.OST_StructuralFraming, BuiltInCategory.OST_Floors };
            foreach (var g in Q.Of(doc, categories).GroupBy(e => new { Level = Q.Level(e), Category = e.Category.Name, Type = Q.Type(e) })
                                                   .OrderBy(g => g.Key.Level).ThenBy(g => g.Key.Category))
            {
                double side = 0, under = 0;
                foreach (var face in g.SelectMany(Q.Solids).SelectMany(s => s.Faces.Cast<Face>()))
                {
                    var box = face.GetBoundingBox();
                    var z = face.ComputeNormal((box.Min + box.Max) / 2).Z;
                    var area = UnitUtils.ConvertFromInternalUnits(face.Area, UnitTypeId.SquareMeters);
                    if (Math.Abs(z) < 0.3) side += area;
                    else if (z < 0 && g.First().Category.Id.Value != (long)BuiltInCategory.OST_StructuralColumns) under += area;
                }
                table.Add(g.Select(e => e.Id.Value), g.Key.Level, g.Key.Category, g.Key.Type, side, under, side + under);
            }
            return table;
        }
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class BoqCommand : ReportCommand
    {
        protected override ReportTable Build(UIApplication app, Document doc)
        {
            var table = new ReportTable("DQE (saisir les prix unitaires)", "N°", "Désignation", "Unité", "Quantité", "Prix unitaire", "Montant")
            { QuantityColumn = 3, PriceColumn = 4, TotalColumn = 5 };
            var n = 1;
            foreach (var g in Q.Of(doc, Sets.Measured).GroupBy(e => new { Category = e.Category.Name, Id = e.Category.Id.Value, Type = Q.Type(e) })
                                                      .OrderBy(g => g.Key.Category).ThenBy(g => g.Key.Type))
            {
                var id = g.Key.Id;
                var unit = "u"; double quantity = g.Count();
                if (id == (long)BuiltInCategory.OST_Walls || id == (long)BuiltInCategory.OST_Roofs || id == (long)BuiltInCategory.OST_Ceilings)
                { unit = "m²"; quantity = g.Sum(Q.Area); }
                else if (Sets.Concrete.Any(c => (long)c == id)) { unit = "m³"; quantity = g.Sum(Q.Volume); }
                table.Add(g.Select(e => e.Id.Value), n++, g.Key.Category + " : " + g.Key.Type, unit, Math.Round(quantity, 3), 0.0, 0.0);
            }
            return table;
        }
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class MaterialCommand : ReportCommand
    {
        protected override ReportTable Build(UIApplication app, Document doc)
        {
            var totals = new Dictionary<long, (double Area, double Volume, HashSet<long> Ids)>();
            foreach (var e in Q.Of(doc, Sets.Measured))
                foreach (var m in e.GetMaterialIds(false))
                {
                    if (!totals.TryGetValue(m.Value, out var t)) t = (0, 0, new HashSet<long>());
                    t.Area += UnitUtils.ConvertFromInternalUnits(e.GetMaterialArea(m, false), UnitTypeId.SquareMeters);
                    t.Volume += UnitUtils.ConvertFromInternalUnits(e.GetMaterialVolume(m), UnitTypeId.CubicMeters);
                    t.Ids.Add(e.Id.Value);
                    totals[m.Value] = t;
                }
            var table = new ReportTable("Métré des matériaux", "Matériau", "Surface (m²)", "Volume (m³)", "Éléments");
            foreach (var p in totals.OrderByDescending(p => p.Value.Volume))
                table.Add(p.Value.Ids, doc.GetElement(new ElementId(p.Key))?.Name ?? "?", p.Value.Area, p.Value.Volume, p.Value.Ids.Count);
            return table;
        }
    }
}
