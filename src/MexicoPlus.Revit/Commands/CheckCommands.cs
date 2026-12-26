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
    internal static class Ask
    {
        /// <summary>Saisie avec aperçu obligatoire ; null si annulé.</summary>
        public static string[] Form(UIApplication app, string title, Func<string[], IEnumerable<string>> preview, params (string Label, string Value)[] fields)
        {
            var window = new FormWindow(title, app.MainWindowHandle,
                fields.Select(f => new KeyValuePair<string, string>(f.Label, f.Value)), preview);
            return window.ShowDialog() == true ? window.Values : null;
        }
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class WarningsCommand : ReportCommand
    {
        protected override ReportTable Build(UIApplication app, Document doc)
        {
            var table = new ReportTable("Avertissements du projet", "Description", "Éléments concernés");
            foreach (var w in doc.GetWarnings())
                table.Add(w.GetFailingElements().Select(i => i.Value), w.GetDescriptionText(), w.GetFailingElements().Count);
            return table;
        }
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class AuditCommand : ReportCommand
    {
        protected override ReportTable Build(UIApplication app, Document doc)
        {
            var table = new ReportTable("Audit du projet", "Contrôle", "Nombre", "Conseil");
            void Add(string name, IEnumerable<Element> items, string advice)
            {
                var list = items.ToList();
                table.Add(list.Select(e => e.Id.Value), name, list.Count, list.Count == 0 ? "Correct" : advice);
            }
            table.Add(null, "Avertissements Revit", doc.GetWarnings().Count, "Voir l'outil Avertissements");
            var rooms = Q.Of(doc, BuiltInCategory.OST_Rooms).OfType<Room>().ToList();
            Add("Pièces non placées", rooms.Where(r => r.Location == null), "Placer ou supprimer");
            Add("Pièces non fermées", rooms.Where(r => r.Location != null && r.Area <= 0), "Fermer les limites");
            Add("Vues non placées sur feuille", Views.Unplaced(doc), "Voir Vues inutilisées");
            Add("Feuilles vides", Q.All<ViewSheet>(doc).Where(s => !s.IsPlaceholder && s.GetAllPlacedViews().Count == 0), "Compléter");
            Add("Imports CAO", Q.All<ImportInstance>(doc).Where(i => !i.IsLinked), "Préférer les liens");
            Add("Groupes", Q.All<Group>(doc), "Vérifier la nécessité");
            Add("Familles in situ", Q.All<FamilyInstance>(doc).Where(f => f.Symbol.Family.IsInPlace), "Remplacer par des familles RFA");
            Add("Modèles liés", Q.All<RevitLinkInstance>(doc), "Voir Modèles liés");
            return table;
        }
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class OpeningCheckCommand : ReportCommand
    {
        protected override ReportTable Build(UIApplication app, Document doc)
        {
            var table = new ReportTable("Contrôle des portes et fenêtres", "Anomalie", "Catégorie", "Type", "Niveau", "Repère");
            var items = Q.Of(doc, BuiltInCategory.OST_Doors, BuiltInCategory.OST_Windows);
            var duplicated = new HashSet<string>(items.GroupBy(e => e.Category.Name + "|" + Q.Text(e, BuiltInParameter.ALL_MODEL_MARK))
                .Where(g => g.Count() > 1).Select(g => g.Key));
            foreach (var e in items)
            {
                var mark = Q.Text(e, BuiltInParameter.ALL_MODEL_MARK);
                var problem = string.IsNullOrWhiteSpace(mark) ? "Repère manquant"
                    : duplicated.Contains(e.Category.Name + "|" + mark) ? "Repère en double"
                    : e is FamilyInstance f && f.Host == null ? "Sans hôte" : null;
                if (problem != null) table.Add(Q.Id(e), problem, e.Category.Name, Q.Type(e), Q.Level(e), mark);
            }
            return table;
        }
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class DuplicateCommand : ReportCommand
    {
        protected override ReportTable Build(UIApplication app, Document doc)
        {
            var table = new ReportTable("Doublons superposés", "Catégorie", "Type", "Niveau", "Exemplaires");
            string Key(XYZ p) => Math.Round(p.X, 2) + "," + Math.Round(p.Y, 2) + "," + Math.Round(p.Z, 2);
            var groups = Q.Of(doc, Sets.Measured).Select(e => new
                {
                    Element = e,
                    Place = e.Location is LocationPoint p ? Key(p.Point)
                        : e.Location is LocationCurve c && c.Curve.IsBound ? Key(c.Curve.GetEndPoint(0)) + "/" + Key(c.Curve.GetEndPoint(1)) : null
                })
                .Where(x => x.Place != null)
                .GroupBy(x => x.Element.GetTypeId().Value + "|" + Q.Level(x.Element) + "|" + x.Place)
                .Where(g => g.Count() > 1);
            foreach (var g in groups)
            {
                var first = g.First().Element;
                table.Add(g.Select(x => x.Element.Id.Value), first.Category.Name, Q.Type(first), Q.Level(first), g.Count());
            }
            return table;
        }
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class DimensionCheckCommand : ReportCommand
    {
        protected override ReportTable Build(UIApplication app, Document doc)
        {
            var minimum = 0.0;
            var ok = Ask.Form(app, "Contrôle des dimensions", v =>
            {
                minimum = Parsing.Number(v[0], "Section minimale") / 100;
                if (minimum <= 0 || minimum > 3) throw new ArgumentException("Section minimale : entre 0 et 300 cm.");
                return new[] { "Poteaux et poutres dont un côté mesure moins de " + v[0] + " cm (encombrement de la section)." };
            }, ("Côté minimal (cm)", "20"));
            if (ok == null) return null;

            var table = new ReportTable("Sections inférieures au minimum", "Catégorie", "Type", "Niveau", "Petit côté (cm)", "Longueur (m)");
            foreach (var e in Q.Of(doc, BuiltInCategory.OST_StructuralColumns, BuiltInCategory.OST_StructuralFraming).OfType<FamilyInstance>())
            {
                // Dimensions dans le repère de la famille, indépendantes de la rotation.
                var box = e.Symbol.get_BoundingBox(null);
                if (box == null) continue;
                var size = box.Max - box.Min;
                var column = e.Category.Id.Value == (long)BuiltInCategory.OST_StructuralColumns;
                var side = Q.Meters(column ? Math.Min(size.X, size.Y) : Math.Min(size.Y, size.Z));
                if (side > 0 && side < minimum - 0.001) table.Add(Q.Id(e), e.Category.Name, Q.Type(e), Q.Level(e), side * 100, Q.Length(e));
            }
            return table;
        }
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class ParameterCheckCommand : ReportCommand
    {
        protected override ReportTable Build(UIApplication app, Document doc)
        {
            var ok = Ask.Form(app, "Contrôle d'un paramètre", v =>
            {
                if (string.IsNullOrWhiteSpace(v[0])) throw new ArgumentException("Nom du paramètre obligatoire.");
                return new[] { "Liste les éléments dont « " + v[0].Trim() + " » est absent ou vide." };
            }, ("Nom exact du paramètre", "Commentaires"));
            if (ok == null) return null;

            var table = new ReportTable("Paramètre vide ou absent : " + ok[0].Trim(), "État", "Catégorie", "Type", "Niveau");
            foreach (var e in Q.Of(doc, Sets.Measured))
            {
                var p = e.LookupParameter(ok[0].Trim()) ?? doc.GetElement(e.GetTypeId())?.LookupParameter(ok[0].Trim());
                var empty = p != null && (!p.HasValue || p.StorageType == StorageType.String && string.IsNullOrWhiteSpace(p.AsString()));
                if (p == null || empty) table.Add(Q.Id(e), p == null ? "Absent" : "Vide", e.Category.Name, Q.Type(e), Q.Level(e));
            }
            return table;
        }
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class ClashCommand : ReportCommand
    {
        private static readonly Dictionary<string, BuiltInCategory> Choices = new Dictionary<string, BuiltInCategory>
        {
            ["Poutres"] = BuiltInCategory.OST_StructuralFraming, ["Poteaux"] = BuiltInCategory.OST_StructuralColumns,
            ["Dalles"] = BuiltInCategory.OST_Floors, ["Murs"] = BuiltInCategory.OST_Walls,
            ["Canalisations"] = BuiltInCategory.OST_PipeCurves, ["Gaines"] = BuiltInCategory.OST_DuctCurves,
            ["Chemins de câbles"] = BuiltInCategory.OST_CableTray, ["Fondations"] = BuiltInCategory.OST_StructuralFoundation
        };

        protected override ReportTable Build(UIApplication app, Document doc)
        {
            var names = string.Join("|", Choices.Keys);
            var ok = Ask.Form(app, "Détection de collisions", v => new[] { "Collisions " + v[0] + " / " + v[1] + " (modèle courant)." },
                ("Première catégorie", names), ("Seconde catégorie", names));
            if (ok == null) return null;

            var table = new ReportTable("Collisions " + ok[0] + " / " + ok[1], ok[0], "Niveau", ok[1], "Identifiants");
            var seen = new HashSet<(long, long)>();
            var second = Q.Of(doc, Choices[ok[1]]).Select(e => e.Id).ToList();
            if (second.Count == 0) return table;
            foreach (var a in Q.Of(doc, Choices[ok[0]]))
                foreach (var b in new FilteredElementCollector(doc, second).WherePasses(new ElementIntersectsElementFilter(a)))
                {
                    if (a.Id == b.Id || !seen.Add((Math.Min(a.Id.Value, b.Id.Value), Math.Max(a.Id.Value, b.Id.Value)))) continue;
                    table.Add(new[] { a.Id.Value, b.Id.Value }, Q.Type(a), Q.Level(a), Q.Type(b), a.Id.Value + " / " + b.Id.Value);
                }
            return table;
        }
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class LinksCommand : ReportCommand
    {
        protected override ReportTable Build(UIApplication app, Document doc)
        {
            var table = new ReportTable("Modèles liés", "Nom", "État", "Épinglé");
            foreach (var link in Q.All<RevitLinkInstance>(doc))
                table.Add(Q.Id(link), link.Name, RevitLinkType.IsLoaded(doc, link.GetTypeId()) ? "Chargé" : "Non chargé", link.Pinned ? "Oui" : "Non");
            return table;
        }
    }
}
