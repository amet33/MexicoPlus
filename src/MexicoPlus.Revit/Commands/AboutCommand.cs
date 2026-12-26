using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace MexicoPlus.Revit.Commands
{
    [Transaction(TransactionMode.ReadOnly)]
    public sealed class AboutCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            TaskDialog.Show("À propos", "MEXICO PLUS BIM TOOLS\nVersion "
                + typeof(AboutCommand).Assembly.GetName().Version.ToString(3) + "\nLogiciel libre et gratuit (licence MIT)\nMexico Plus, Dakar");
            return Result.Succeeded;
        }
    }
}
