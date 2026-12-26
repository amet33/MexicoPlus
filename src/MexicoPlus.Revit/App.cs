using System;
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
                var architecture = app.CreateRibbonPanel(Tab, "Architecture");
                Add(architecture, typeof(LevelsCommand), "Niveaux", "niveaux");
                Add(architecture, typeof(GridsCommand), "Axes", "axes");
                Add(architecture, typeof(RoomNumberingCommand), "Numéroter\nles pièces", "pieces");
                var site = app.CreateRibbonPanel(Tab, "Site et 3D");
                Add(site, typeof(OsmImportCommand), "Contexte\nurbain", "osm");
                Add(site, typeof(GlbExportCommand), "Export\nGLB", "glb");
                Add(app.CreateRibbonPanel(Tab, "Intelligence artificielle"), typeof(AiCommand), "Pilotage\nIA", "ia");
                Add(app.CreateRibbonPanel(Tab, "Aide"), typeof(AboutCommand), "À propos", "apropos");
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                Log.Write("Démarrage : " + ex);
                return Result.Failed;
            }
        }

        public Result OnShutdown(UIControlledApplication app) => Result.Succeeded;

        private static void Add(RibbonPanel panel, Type command, string text, string icon)
        {
            var data = new PushButtonData(command.Name, text, command.Assembly.Location, command.FullName)
            {
                LargeImage = Images.Load(icon + "32.png"),
                Image = Images.Load(icon + "16.png")
            };
            panel.AddItem(data);
        }
    }
}
