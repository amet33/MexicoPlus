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
    internal static class Views
    {
        private static readonly ViewType[] Printable =
        { ViewType.FloorPlan, ViewType.CeilingPlan, ViewType.EngineeringPlan, ViewType.Section, ViewType.Elevation,
          ViewType.Detail, ViewType.DraftingView, ViewType.ThreeD };

        public static List<View> Model(Document doc) =>
            Q.All<View>(doc).Where(v => !v.IsTemplate && Printable.Contains(v.ViewType)).ToList();

        public static List<View> Unplaced(Document doc)
        {
            var placed = new HashSet<long>(Q.All<Viewport>(doc).Select(v => v.ViewId.Value));
            return Model(doc).Where(v => !placed.Contains(v.Id.Value) &&
                v.GetDependentViewIds().All(d => !placed.Contains(d.Value))).ToList();
        }

        public static List<ViewSheet> Sheets(Document doc, string filter) =>
            Q.All<ViewSheet>(doc).Where(s => !s.IsPlaceholder && (s.SheetNumber + " " + s.Name).IndexOf(filter.Trim(), StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderBy(s => s.SheetNumber).ToList();
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class CreateSheetsCommand : CommandBase
    {
        protected override Result Run(UIApplication app, Document doc)
        {
            var blocks = new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_TitleBlocks)
                .OfClass(typeof(FamilySymbol)).Cast<FamilySymbol>().ToList();
            var names = blocks.Select(b => (b.FamilyName + " : " + b.Name).Replace('|', ' ')).ToList();
            if (names.Count == 0) names.Add("(sans cartouche)");
            var existing = new HashSet<string>(Q.All<ViewSheet>(doc).Select(s => s.SheetNumber), StringComparer.OrdinalIgnoreCase);
            var plan = new List<(string Number, string Name)>();
            var ok = Ask.Form(app, "Création de feuilles", v =>
            {
                plan.Clear();
                var start = Parsing.Integer(v[3], "Premier numéro", 0, 9999);
                var titles = v[1].Split(';').Select(t => t.Trim()).Where(t => t.Length > 0).ToList();
                if (titles.Count == 0 || titles.Count > 100) throw new ArgumentException("Saisir de 1 à 100 titres séparés par ;");
                for (var i = 0; i < titles.Count; i++)
                {
                    var number = v[2].Trim() + (start + i).ToString("000");
                    if (existing.Contains(number)) throw new ArgumentException("La feuille " + number + " existe déjà.");
                    plan.Add((number, titles[i]));
                }
                return plan.Select(p => p.Number + "  " + p.Name);
            }, ("Cartouche", string.Join("|", names) + "|"), ("Titres séparés par ;", "Plan de fondation;Plan de coffrage;Coupes"),
               ("Préfixe", "PL-"), ("Premier numéro", "1"));
            if (ok == null) return Result.Cancelled;

            var index = names.IndexOf(ok[0]);
            InTransaction(doc, "feuilles", () =>
            {
                var block = blocks.Count > 0 && index >= 0 ? blocks[index].Id : ElementId.InvalidElementId;
                foreach (var p in plan)
                {
                    var sheet = ViewSheet.Create(doc, block);
                    sheet.SheetNumber = p.Number;
                    sheet.Name = p.Name;
                }
            });
            return Result.Succeeded;
        }
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class NumberSheetsCommand : CommandBase
    {
        protected override Result Run(UIApplication app, Document doc)
        {
            var plan = new List<(ViewSheet Sheet, string Number)>();
            var ok = Ask.Form(app, "Numérotation des plans", v =>
            {
                var selected = Views.Sheets(doc, v[0]);
                if (selected.Count == 0) throw new ArgumentException("Aucune feuille ne correspond.");
                var start = Parsing.Integer(v[2], "Premier numéro", 0, 9999);
                plan = selected.Select((s, i) => (s, v[1].Trim() + (start + i).ToString("000"))).ToList();
                var others = new HashSet<string>(Q.All<ViewSheet>(doc).Where(s => selected.All(x => x.Id != s.Id)).Select(s => s.SheetNumber), StringComparer.OrdinalIgnoreCase);
                var clash = plan.FirstOrDefault(p => others.Contains(p.Number));
                if (clash.Sheet != null) throw new ArgumentException("Numéro déjà utilisé : " + clash.Number);
                return plan.Select(p => p.Sheet.SheetNumber + "  devient  " + p.Number + "  (" + p.Sheet.Name + ")");
            }, ("Feuilles contenant (vide : toutes)", ""), ("Préfixe", "PL-"), ("Premier numéro", "1"));
            if (ok == null) return Result.Cancelled;

            InTransaction(doc, "numérotation des plans", () =>
            {
                foreach (var p in plan) p.Sheet.SheetNumber = "MP_TMP_" + p.Sheet.Id.Value;
                foreach (var p in plan) p.Sheet.SheetNumber = p.Number;
            });
            return Result.Succeeded;
        }
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class RenameViewsCommand : CommandBase
    {
        protected override Result Run(UIApplication app, Document doc)
        {
            var plan = new List<(View View, string Name)>();
            var ok = Ask.Form(app, "Renommage des vues", v =>
            {
                if (v[0].Length == 0 && v[2].Length == 0 && v[3].Length == 0) throw new ArgumentException("Saisir une modification.");
                var views = Views.Model(doc);
                plan = views.Select(x => (x, v[2] + (v[0].Length == 0 ? x.Name : x.Name.Replace(v[0], v[1])) + v[3]))
                            .Where(p => p.Item2 != p.Item1.Name).ToList();
                if (plan.Any(p => p.Name.IndexOfAny(new[] { '\\', ':', '{', '}', '[', ']', '|', ';', '<', '>', '?', '`', '~' }) >= 0 || p.Name.Trim().Length == 0))
                    throw new ArgumentException("Un nom obtenu est vide ou contient un caractère interdit (les vues { } doivent être exclues par le texte recherché).");
                return plan.Select(p => p.View.Name + "  devient  " + p.Name);
            }, ("Rechercher", ""), ("Remplacer par", ""), ("Ajouter au début", ""), ("Ajouter à la fin", ""));
            if (ok == null) return Result.Cancelled;

            InTransaction(doc, "renommage des vues", () => { foreach (var p in plan) p.View.Name = p.Name; });
            return Result.Succeeded;
        }
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class DeleteViewsCommand : CommandBase
    {
        protected override Result Run(UIApplication app, Document doc)
        {
            var plan = new List<View>();
            var active = doc.ActiveView.Id;
            var ok = Ask.Form(app, "Vues inutilisées (suppression)", v =>
            {
                if (v[0].Trim().Length == 0) throw new ArgumentException("Saisir un filtre, ou * pour toutes les vues non placées.");
                plan = Views.Unplaced(doc).Where(x => x.Id != active &&
                    (v[0].Trim() == "*" || x.Name.IndexOf(v[0].Trim(), StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
                return plan.Select(x => "SUPPRIMER  " + x.ViewType + " : " + x.Name);
            }, ("Vues non placées dont le nom contient (* : toutes)", ""));
            if (ok == null) return Result.Cancelled;

            var confirm = TaskDialog.Show("MEXICO PLUS", "Supprimer " + plan.Count + " vue(s) ? Les annotations de ces vues seront perdues.",
                TaskDialogCommonButtons.Yes | TaskDialogCommonButtons.No, TaskDialogResult.No);
            if (confirm != TaskDialogResult.Yes) return Result.Cancelled;
            var ids = plan.Select(x => x.Id).ToList();
            InTransaction(doc, "suppression de vues", () =>
            {
                var placed = Q.All<Viewport>(doc).Select(x => x.ViewId).ToList();
                foreach (var id in ids) if (doc.GetElement(id) != null) doc.Delete(id);
                // Revit supprime aussi les vues rattachées : tout annuler si une vue placée disparaît.
                if (placed.Any(id => doc.GetElement(id) == null))
                    throw new InvalidOperationException("Une vue placée sur feuille dépend des vues choisies.");
            });
            return Result.Succeeded;
        }
    }

    public abstract class BatchExportCommand : CommandBase
    {
        protected abstract string Format { get; }
        protected abstract bool Export(Document doc, string folder, ViewSheet sheet, string name);

        protected override Result Run(UIApplication app, Document doc)
        {
            var sheets = new List<ViewSheet>();
            var ok = Ask.Form(app, "Export " + Format + " par lots", v =>
            {
                sheets = Views.Sheets(doc, v[0]).Where(s => s.CanBePrinted).ToList();
                return sheets.Select(s => s.SheetNumber + "  " + s.Name);
            }, ("Feuilles contenant (vide : toutes)", ""));
            if (ok == null) return Result.Cancelled;
            var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "Dossier des fichiers " + Format };
            if (dialog.ShowDialog() != true) return Result.Cancelled;

            var failed = new List<string>();
            foreach (var sheet in sheets)
            {
                var name = new string((sheet.SheetNumber + " " + sheet.Name).Select(c => System.IO.Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray());
                if (!Export(doc, dialog.FolderName, sheet, name)) failed.Add(sheet.SheetNumber);
            }
            TaskDialog.Show("MEXICO PLUS", (sheets.Count - failed.Count) + " feuille(s) exportée(s)." +
                (failed.Count > 0 ? "\nÉchecs : " + string.Join(", ", failed) : ""));
            return Result.Succeeded;
        }
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class PdfExportCommand : BatchExportCommand
    {
        protected override string Format => "PDF";
        protected override bool Export(Document doc, string folder, ViewSheet sheet, string name) =>
            doc.Export(folder, new List<ElementId> { sheet.Id }, new PDFExportOptions { Combine = true, FileName = name });
    }

    [Transaction(TransactionMode.Manual)]
    public sealed class DwgExportCommand : BatchExportCommand
    {
        protected override string Format => "DWG";
        protected override bool Export(Document doc, string folder, ViewSheet sheet, string name) =>
            doc.Export(folder, name, new List<ElementId> { sheet.Id }, new DWGExportOptions { MergedViews = true });
    }
}
