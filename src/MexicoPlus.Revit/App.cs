using System;
using System.Linq;
using Autodesk.Revit.UI;
using MexicoPlus.Revit.Commands;
using MexicoPlus.Revit.Infrastructure;
using MexicoPlus.Revit.UI;

namespace MexicoPlus.Revit
{
    public sealed class App : IExternalApplication
    {
        private const string Tab = "MEXICO PLUS";

        public Result OnStartup(UIControlledApplication app)
        {
            try
            {
                app.CreateRibbonTab(Tab);
                Panel(app, "Architecture",
                    (typeof(LevelsCommand), "Niveaux", "niveaux"), (typeof(GridsCommand), "Axes", "axes"),
                    (typeof(PlanViewsCommand), "Vues par niveau", "vues"), (typeof(RoomNumberingCommand), "Numéroter pièces", "pieces"),
                    (typeof(RoomListCommand), "Pièces et surfaces", "surfaces"), (typeof(WallListCommand), "Murs", "murs"),
                    (typeof(DoorListCommand), "Portes", "portes"), (typeof(WindowListCommand), "Fenêtres", "fenetres"),
                    (typeof(EquipmentListCommand), "Mobilier, sanitaires", "mobilier"));
                Panel(app, "Structure",
                    (typeof(ColumnsCommand), "Poteaux en série", "poteauxserie"), (typeof(BeamsCommand), "Poutres en série", "poutresserie"),
                    (typeof(FootingsCommand), "Semelles auto", "semelles"), (typeof(DimensionCheckCommand), "Contrôle sections", "sections"),
                    (typeof(ColumnListCommand), "Poteaux", "poteaux"), (typeof(BeamListCommand), "Poutres", "poutres"),
                    (typeof(SlabListCommand), "Dalles", "dalles"), (typeof(FoundationListCommand), "Fondations", "fondations"),
                    (typeof(NetworkListCommand), "Réseaux VRD", "reseaux"));
                Panel(app, "Métrés",
                    (typeof(BoqCommand), "DQE", "dqe"), (typeof(QuantitiesByLevelCommand), "Par niveau", "parniveau"),
                    (typeof(QuantitiesByTypeCommand), "Par type", "partype"), (typeof(ConcreteCommand), "Béton", "beton"),
                    (typeof(FormworkCommand), "Coffrage", "coffrage"), (typeof(MaterialCommand), "Matériaux", "materiaux"),
                    (typeof(SelectionSumCommand), "Cumul sélection", "cumul"));
                Panel(app, "Documentation",
                    (typeof(CreateSheetsCommand), "Créer feuilles", "feuilles"), (typeof(NumberSheetsCommand), "Numéroter plans", "numplans"),
                    (typeof(SheetListCommand), "Liste des plans", "listeplans"), (typeof(RenameViewsCommand), "Renommer vues", "renommer"),
                    (typeof(PdfExportCommand), "PDF par lots", "pdf"), (typeof(DwgExportCommand), "DWG par lots", "dwg"),
                    (typeof(LevelListCommand), "Tableau niveaux", "tabniveaux"), (typeof(DeleteViewsCommand), "Vues inutilisées", "purge"));
                Panel(app, "Contrôle BIM",
                    (typeof(AuditCommand), "Audit projet", "audit"), (typeof(WarningsCommand), "Avertissements", "alertes"),
                    (typeof(ClashCommand), "Collisions", "collisions"), (typeof(DuplicateCommand), "Doublons", "doublons"),
                    (typeof(OpeningCheckCommand), "Contrôle baies", "baies"), (typeof(ParameterCheckCommand), "Paramètres vides", "parametres"),
                    (typeof(LinksCommand), "Modèles liés", "liens"));
                Panel(app, "Modification",
                    (typeof(AutoMarkCommand), "Repérage auto", "reperage"), (typeof(SetParameterCommand), "Paramètre en masse", "masse"),
                    (typeof(SimilarCommand), "Sélect. similaires", "similaires"), (typeof(IsolateStructureCommand), "Isoler structure", "isoler"),
                    (typeof(SectionBoxCommand), "Zone de coupe", "coupe"), (typeof(ResetViewCommand), "Tout réafficher", "afficher"));
                Panel(app, "Site, 3D et IA",
                    (typeof(OsmImportCommand), "Contexte urbain", "osm"), (typeof(GlbExportCommand), "Export GLB", "glb"),
                    (typeof(AiCommand), "Pilotage IA", "ia"), (typeof(AboutCommand), "À propos", "apropos"));
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                Log.Write("Démarrage : " + ex);
                return Result.Failed;
            }
        }

        public Result OnShutdown(UIControlledApplication app) => Result.Succeeded;

        /// <summary>Boutons empilés par trois pour tout faire tenir dans le ruban.</summary>
        private static void Panel(UIControlledApplication app, string name, params (Type Command, string Text, string Icon)[] tools)
        {
            var panel = app.CreateRibbonPanel(Tab, name);
            for (var i = 0; i < tools.Length; i += 3)
            {
                var data = tools.Skip(i).Take(3).Select(t => new PushButtonData(t.Command.Name, t.Text, t.Command.Assembly.Location, t.Command.FullName)
                {
                    ToolTip = t.Text,
                    LargeImage = Images.Load(t.Icon + "32.png"),
                    Image = Images.Load(t.Icon + "16.png")
                }).ToArray();
                if (data.Length == 3) panel.AddStackedItems(data[0], data[1], data[2]);
                else if (data.Length == 2) panel.AddStackedItems(data[0], data[1]);
                else panel.AddItem(data[0]);
            }
        }
    }
}
