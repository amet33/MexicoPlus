using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace MexicoPlus.Core
{
    /// <summary>Maillage en mètres, Z vers le haut.</summary>
    public sealed class MeshData
    {
        public List<float> Positions { get; } = new List<float>();
        public List<int> Indices { get; } = new List<int>();
        public float Red { get; set; } = 0.7f;
        public float Green { get; set; } = 0.7f;
        public float Blue { get; set; } = 0.7f;

        public void AddTriangle(double[] a, double[] b, double[] c)
        {
            foreach (var p in new[] { a, b, c })
            {
                Indices.Add(Positions.Count / 3);
                // glTF utilise Y vers le haut.
                Positions.Add((float)p[0]); Positions.Add((float)p[2]); Positions.Add((float)-p[1]);
            }
        }
    }

    /// <summary>Écriture d'un fichier glTF 2.0 binaire (.glb).</summary>
    public static class GlbWriter
    {
        public static void Write(Stream stream, IEnumerable<MeshData> meshes)
        {
            var list = meshes.Where(m => m.Indices.Count > 0).ToList();
            if (list.Count == 0) throw new ArgumentException("Aucune géométrie à exporter.");
            var bin = new MemoryStream();
            var data = new BinaryWriter(bin);
            var views = new List<string>(); var accessors = new List<string>(); var materials = new List<string>();
            var gltfMeshes = new List<string>(); var nodes = new List<string>();
            for (var i = 0; i < list.Count; i++)
            {
                var m = list[i];
                var start = bin.Length;
                foreach (var v in m.Positions) data.Write(v);
                views.Add("{\"buffer\":0,\"byteOffset\":" + start + ",\"byteLength\":" + (bin.Length - start) + ",\"target\":34962}");
                var min = new float[3]; var max = new float[3];
                for (var axis = 0; axis < 3; axis++)
                {
                    var values = m.Positions.Where((v, k) => k % 3 == axis).ToList();
                    min[axis] = values.Min(); max[axis] = values.Max();
                }
                accessors.Add("{\"bufferView\":" + 2 * i + ",\"componentType\":5126,\"count\":" + m.Positions.Count / 3 +
                              ",\"type\":\"VEC3\",\"min\":" + Array(min) + ",\"max\":" + Array(max) + "}");
                start = bin.Length;
                foreach (var v in m.Indices) data.Write(v);
                views.Add("{\"buffer\":0,\"byteOffset\":" + start + ",\"byteLength\":" + (bin.Length - start) + ",\"target\":34963}");
                accessors.Add("{\"bufferView\":" + (2 * i + 1) + ",\"componentType\":5125,\"count\":" + m.Indices.Count + ",\"type\":\"SCALAR\"}");
                materials.Add("{\"pbrMetallicRoughness\":{\"baseColorFactor\":" + Array(new[] { m.Red, m.Green, m.Blue, 1f }) +
                              ",\"metallicFactor\":0},\"doubleSided\":true}");
                gltfMeshes.Add("{\"primitives\":[{\"attributes\":{\"POSITION\":" + 2 * i + "},\"indices\":" + (2 * i + 1) + ",\"material\":" + i + "}]}");
                nodes.Add("{\"mesh\":" + i + "}");
            }
            var json = "{\"asset\":{\"version\":\"2.0\",\"generator\":\"MEXICO PLUS\"},\"scene\":0,\"scenes\":[{\"nodes\":[" +
                string.Join(",", Enumerable.Range(0, list.Count)) + "]}],\"nodes\":[" + string.Join(",", nodes) +
                "],\"meshes\":[" + string.Join(",", gltfMeshes) + "],\"materials\":[" + string.Join(",", materials) +
                "],\"accessors\":[" + string.Join(",", accessors) + "],\"bufferViews\":[" + string.Join(",", views) +
                "],\"buffers\":[{\"byteLength\":" + bin.Length + "}]}";
            var jsonBytes = Encoding.UTF8.GetBytes(json.PadRight((Encoding.UTF8.GetByteCount(json) + 3) / 4 * 4));
            var binBytes = bin.ToArray();
            var output = new BinaryWriter(stream);
            output.Write(0x46546C67u); output.Write(2u); output.Write((uint)(28 + jsonBytes.Length + binBytes.Length));
            output.Write((uint)jsonBytes.Length); output.Write(0x4E4F534Au); output.Write(jsonBytes);
            output.Write((uint)binBytes.Length); output.Write(0x004E4942u); output.Write(binBytes);
            output.Flush();
        }

        private static string Array(float[] v) => "[" + string.Join(",", v.Select(x => x.ToString("R", CultureInfo.InvariantCulture))) + "]";
    }
}
