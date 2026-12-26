using System.Collections.Generic;
using System.IO;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using MexicoPlus.Core;
using MexicoPlus.Revit.Infrastructure;

namespace MexicoPlus.Revit.Commands
{
    /// <summary>Export de la vue 3D active (modèles liés non inclus).</summary>
    [Transaction(TransactionMode.ReadOnly)]
    public sealed class GlbExportCommand : CommandBase
    {
        protected override Result Run(UIApplication app, Document doc)
        {
            var view = doc.ActiveView as View3D;
            if (view == null)
            {
                TaskDialog.Show("MEXICO PLUS", "Activez une vue 3D avant l'export.");
                return Result.Cancelled;
            }
            var dialog = new Microsoft.Win32.SaveFileDialog { Filter = "glTF binaire (*.glb)|*.glb", FileName = "maquette.glb" };
            if (dialog.ShowDialog() != true) return Result.Cancelled;

            var meshes = new Dictionary<string, MeshData>();
            var options = new Options { View = view };
            foreach (var element in new FilteredElementCollector(doc, view.Id).WhereElementIsNotElementType())
                Collect(doc, element.get_Geometry(options), meshes);

            // Écriture dans un fichier temporaire pour ne pas détruire un export existant en cas d'erreur.
            var temp = dialog.FileName + ".tmp";
            using (var stream = File.Create(temp)) GlbWriter.Write(stream, meshes.Values);
            File.Copy(temp, dialog.FileName, true);
            File.Delete(temp);
            Log.Write("Export GLB : " + dialog.FileName);
            TaskDialog.Show("MEXICO PLUS", "Export terminé :\n" + dialog.FileName);
            return Result.Succeeded;
        }

        private static void Collect(Document doc, GeometryElement geometry, Dictionary<string, MeshData> meshes)
        {
            if (geometry == null) return;
            foreach (var item in geometry)
            {
                if (item is GeometryInstance instance) Collect(doc, instance.GetInstanceGeometry(), meshes);
                else if (item is Solid solid)
                {
                    foreach (Face face in solid.Faces) Add(doc, face.Triangulate(), face.MaterialElementId, meshes);
                }
                else if (item is Mesh mesh) Add(doc, mesh, mesh.MaterialElementId, meshes);
            }
        }

        private static void Add(Document doc, Mesh mesh, ElementId materialId, Dictionary<string, MeshData> meshes)
        {
            if (mesh == null) return;
            var key = materialId.ToString();
            if (!meshes.TryGetValue(key, out var data))
            {
                data = meshes[key] = new MeshData();
                var color = (doc.GetElement(materialId) as Material)?.Color;
                if (color != null && color.IsValid)
                {
                    data.Red = Linear(color.Red); data.Green = Linear(color.Green); data.Blue = Linear(color.Blue);
                }
            }
            for (var i = 0; i < mesh.NumTriangles; i++)
            {
                var t = mesh.get_Triangle(i);
                data.AddTriangle(Meters(t.get_Vertex(0)), Meters(t.get_Vertex(1)), Meters(t.get_Vertex(2)));
            }
        }

        // glTF attend des couleurs linéaires.
        private static float Linear(byte value) => (float)System.Math.Pow(value / 255.0, 2.2);

        private static double[] Meters(XYZ p) => new[]
        {
            UnitUtils.ConvertFromInternalUnits(p.X, UnitTypeId.Meters),
            UnitUtils.ConvertFromInternalUnits(p.Y, UnitTypeId.Meters),
            UnitUtils.ConvertFromInternalUnits(p.Z, UnitTypeId.Meters)
        };
    }
}
