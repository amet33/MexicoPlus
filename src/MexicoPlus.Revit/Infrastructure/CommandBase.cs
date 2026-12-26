using System;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace MexicoPlus.Revit.Infrastructure
{
    /// <summary>Gestion commune des erreurs, du journal et des transactions.</summary>
    public abstract class CommandBase : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            try
            {
                var doc = data.Application.ActiveUIDocument?.Document;
                if (doc == null || doc.IsFamilyDocument || doc.IsReadOnly)
                {
                    TaskDialog.Show("MEXICO PLUS", "Ouvrez un projet Revit modifiable.");
                    return Result.Cancelled;
                }
                return Run(data.Application, doc);
            }
            catch (Exception ex)
            {
                Log.Write(GetType().Name + " : " + ex);
                TaskDialog.Show("MEXICO PLUS", "Opération annulée : " + ex.Message);
                return Result.Cancelled;
            }
        }

        protected abstract Result Run(UIApplication app, Document doc);

        /// <summary>Exécute l'action dans une transaction annulée en cas d'erreur.</summary>
        protected static void InTransaction(Document doc, string name, Action action)
        {
            using (var t = new Transaction(doc, "MEXICO PLUS : " + name))
            {
                t.Start();
                action();
                if (t.Commit() != TransactionStatus.Committed)
                    throw new InvalidOperationException("Revit n'a pas validé la transaction.");
            }
            Log.Write(name + " : transaction validée dans " + doc.Title);
        }
    }
}
