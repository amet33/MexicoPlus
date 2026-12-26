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
    /// <summary>Pilotage par IA (clé gratuite ou payante en ligne, ou Ollama en local).</summary>
    [Transaction(TransactionMode.Manual)]
    public sealed class AiCommand : CommandBase
    {
        protected override Result Run(UIApplication app, Document doc)
        {
            var levels = new FilteredElementCollector(doc).OfClass(typeof(Level)).Cast<Level>().ToDictionary(l => l.Name, StringComparer.OrdinalIgnoreCase);
            var context = "Niveaux existants (nom : altitude) : " +
                string.Join(" ; ", levels.Values.Select(l => l.Name + " : " + Math.Round(UnitUtils.ConvertFromInternalUnits(l.Elevation, UnitTypeId.Meters), 3)));

            AiPlan plan = null;
            var window = new FormWindow("Pilotage par IA", app.MainWindowHandle, new[]
            {
                new KeyValuePair<string, string>("Fournisseur", string.Join("|", AiProvider.All.Select(p => p.Name))),
                new KeyValuePair<string, string>("Clé API (vide : clé enregistrée ; inutile pour Ollama)", ""),
                new KeyValuePair<string, string>("Modèle (vide : modèle par défaut)", ""),
                new KeyValuePair<string, string>("Demande (envoyée au fournisseur avec les noms des niveaux)", "")
            }, v =>
            {
                if (string.IsNullOrWhiteSpace(v[3])) throw new ArgumentException("Décrivez ce qu'il faut créer.");
                plan = AiPlan.Parse(AiClient.Ask(AiProvider.ByName(v[0]), v[1], v[2], context, v[3]), levels.Keys);
                if (plan.Levels.Count + plan.Walls.Count == 0)
                    throw new ArgumentException(plan.Message.Length > 0 ? plan.Message : "Aucune action proposée.");
                return plan.Levels.Select(l => "Niveau " + l.Name + " à " + l.ElevationMeters + " m")
                    .Concat(plan.Walls.Select(w => "Mur " + w.Level + " : (" + w.X1 + " ; " + w.Y1 + ") à (" + w.X2 + " ; " + w.Y2 + "), h " + w.Height + " m"));
            });
            if (window.ShowDialog() != true) return Result.Cancelled;

            InTransaction(doc, "pilotage IA", () =>
            {
                foreach (var spec in plan.Levels)
                {
                    var level = Level.Create(doc, Feet(spec.ElevationMeters));
                    level.Name = spec.Name;
                    levels[spec.Name] = level;
                }
                if (plan.Walls.Count == 0) return;
                var type = doc.GetDefaultElementTypeId(ElementTypeGroup.WallType);
                foreach (var w in plan.Walls)
                {
                    var line = Line.CreateBound(new XYZ(Feet(w.X1), Feet(w.Y1), 0), new XYZ(Feet(w.X2), Feet(w.Y2), 0));
                    Wall.Create(doc, line, type, levels[w.Level].Id, Feet(w.Height), 0, false, false);
                }
            });
            return Result.Succeeded;
        }

        private static double Feet(double meters) => UnitUtils.ConvertToInternalUnits(meters, UnitTypeId.Meters);
    }
}
