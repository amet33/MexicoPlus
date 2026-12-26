using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.UI;
using MexicoPlus.Core;
using MexicoPlus.Revit.Infrastructure;
using MexicoPlus.Revit.UI;

namespace MexicoPlus.Revit.Commands
{
    [Transaction(TransactionMode.Manual)]
    public sealed class RoomNumberingCommand : CommandBase
    {
        protected override Result Run(UIApplication app, Document doc)
        {
            var rooms = new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_Rooms)
                .WhereElementIsNotElementType().OfType<Room>()
                .Where(r => r.Area > 0 && r.Level != null && r.Location is LocationPoint)
                .ToList();
            if (rooms.Count == 0)
            {
                TaskDialog.Show("MEXICO PLUS", "Aucune pièce placée et fermée dans le projet.");
                return Result.Cancelled;
            }

            // ElementId.ToString() évite les différences Value/IntegerValue entre versions.
            var byId = rooms.ToDictionary(r => long.Parse(r.Id.ToString()));
            var infos = byId.Select(p =>
            {
                var point = ((LocationPoint)p.Value.Location).Point;
                return new RoomInfo(p.Key, p.Value.Level.Name, Meters(p.Value.Level.Elevation),
                    Meters(point.X), Meters(point.Y), p.Value.Number);
            }).ToList();

            IReadOnlyList<RoomNumber> plan = null;
            var window = new FormWindow("Numérotation des pièces", app.MainWindowHandle, new[]
            {
                new KeyValuePair<string, string>("Préfixe", ""),
                new KeyValuePair<string, string>("Rang du niveau le plus bas", "0"),
                new KeyValuePair<string, string>("Tolérance de rangée (m)", "1,0")
            }, v =>
            {
                plan = RoomNumbering.Plan(infos, v[0], Parsing.Integer(v[1], "Rang", 0, 99), Parsing.Number(v[2], "Tolérance"));
                return plan.Select(n => n.Room.LevelName + " : " + n.Room.CurrentNumber + "  devient  " + n.Number);
            });
            if (window.ShowDialog() != true) return Result.Cancelled;

            InTransaction(doc, "numérotation des pièces", () =>
            {
                // Numéros temporaires pour éviter les doublons pendant la permutation.
                foreach (var item in plan) byId[item.Room.Id].Number = "MP_TMP_" + item.Room.Id;
                foreach (var item in plan) byId[item.Room.Id].Number = item.Number;
            });
            return Result.Succeeded;
        }

        private static double Meters(double feet) => UnitUtils.ConvertFromInternalUnits(feet, UnitTypeId.Meters);
    }
}
