using System.Linq;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.UI;
using MexicoPlus.Core;
using MexicoPlus.Revit.Infrastructure;

namespace MexicoPlus.Revit.Commands
{
    /// <summary>Nomenclature des éléments d'une ou plusieurs catégories.</summary>
    public abstract class ElementListCommand : ReportCommand
    {
        protected abstract string Name { get; }
        protected abstract BuiltInCategory[] Categories { get; }

        protected override ReportTable Build(UIApplication app, Document doc)
        {
            var table = new ReportTable(Name, "Repère", "Famille", "Type", "Niveau", "Longueur (m)", "Surface (m²)", "Volume (m³)", "Commentaires");
            foreach (var e in Q.Of(doc, Categories).OrderBy(Q.Level).ThenBy(Q.Type))
                table.Add(Q.Id(e), Q.Text(e, BuiltInParameter.ALL_MODEL_MARK), Q.Family(e), Q.Type(e), Q.Level(e),
                    Q.Length(e), Q.Area(e), Q.Volume(e), Q.Text(e, BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS));
            return table;
        }
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class WallListCommand : ElementListCommand
    { protected override string Name => "Nomenclature des murs"; protected override BuiltInCategory[] Categories => new[] { BuiltInCategory.OST_Walls }; }

    [Transaction(TransactionMode.Manual)]
    public sealed class DoorListCommand : ElementListCommand
    { protected override string Name => "Nomenclature des portes"; protected override BuiltInCategory[] Categories => new[] { BuiltInCategory.OST_Doors }; }

    [Transaction(TransactionMode.Manual)]
    public sealed class WindowListCommand : ElementListCommand
    { protected override string Name => "Nomenclature des fenêtres"; protected override BuiltInCategory[] Categories => new[] { BuiltInCategory.OST_Windows }; }

    [Transaction(TransactionMode.Manual)]
    public sealed class ColumnListCommand : ElementListCommand
    { protected override string Name => "Nomenclature des poteaux"; protected override BuiltInCategory[] Categories => new[] { BuiltInCategory.OST_StructuralColumns }; }

    [Transaction(TransactionMode.Manual)]
    public sealed class BeamListCommand : ElementListCommand
    { protected override string Name => "Nomenclature des poutres"; protected override BuiltInCategory[] Categories => new[] { BuiltInCategory.OST_StructuralFraming }; }

    [Transaction(TransactionMode.Manual)]
    public sealed class SlabListCommand : ElementListCommand
    { protected override string Name => "Nomenclature des dalles"; protected override BuiltInCategory[] Categories => new[] { BuiltInCategory.OST_Floors }; }

    [Transaction(TransactionMode.Manual)]
    public sealed class FoundationListCommand : ElementListCommand
    { protected override string Name => "Nomenclature des fondations"; protected override BuiltInCategory[] Categories => new[] { BuiltInCategory.OST_StructuralFoundation }; }

    [Transaction(TransactionMode.Manual)]
    public sealed class NetworkListCommand : ElementListCommand
    {
        protected override string Name => "Réseaux et canalisations";
        protected override BuiltInCategory[] Categories => new[]
        { BuiltInCategory.OST_PipeCurves, BuiltInCategory.OST_DuctCurves, BuiltInCategory.OST_CableTray, BuiltInCategory.OST_Conduit };
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class EquipmentListCommand : ElementListCommand
    {
        protected override string Name => "Mobilier et sanitaires";
        protected override BuiltInCategory[] Categories => new[]
        { BuiltInCategory.OST_Furniture, BuiltInCategory.OST_PlumbingFixtures, BuiltInCategory.OST_SpecialityEquipment };
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class RoomListCommand : ReportCommand
    {
        protected override ReportTable Build(UIApplication app, Document doc)
        {
            var table = new ReportTable("Tableau des pièces et surfaces", "Numéro", "Nom", "Niveau", "Surface (m²)", "Périmètre (m)", "État");
            foreach (var r in Q.Of(doc, BuiltInCategory.OST_Rooms).OfType<Room>().OrderBy(r => r.Number))
                table.Add(Q.Id(r), r.Number, Q.Text(r, BuiltInParameter.ROOM_NAME), Q.Level(r),
                    UnitUtils.ConvertFromInternalUnits(r.Area, UnitTypeId.SquareMeters), Q.Meters(r.Perimeter),
                    r.Location == null ? "Non placée" : r.Area <= 0 ? "Non fermée" : "Correcte");
            return table;
        }
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class SheetListCommand : ReportCommand
    {
        protected override ReportTable Build(UIApplication app, Document doc)
        {
            var table = new ReportTable("Liste des plans", "Numéro", "Nom de la feuille", "Vues placées", "Révision");
            foreach (var s in Q.All<ViewSheet>(doc).Where(s => !s.IsPlaceholder).OrderBy(s => s.SheetNumber))
                table.Add(Q.Id(s), s.SheetNumber, s.Name, s.GetAllPlacedViews().Count, Q.Text(s, BuiltInParameter.SHEET_CURRENT_REVISION));
            return table;
        }
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class LevelListCommand : ReportCommand
    {
        protected override ReportTable Build(UIApplication app, Document doc)
        {
            var table = new ReportTable("Niveaux du projet", "Niveau", "Altitude (m)", "Hauteur jusqu'au suivant (m)");
            var levels = Q.All<Level>(doc).OrderBy(l => l.Elevation).ToList();
            for (var i = 0; i < levels.Count; i++)
                table.Add(Q.Id(levels[i]), levels[i].Name, Q.Meters(levels[i].Elevation),
                    i + 1 < levels.Count ? Q.Meters(levels[i + 1].Elevation - levels[i].Elevation) : 0.0);
            return table;
        }
    }
}
