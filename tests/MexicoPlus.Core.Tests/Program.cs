using System;
using System.Linq;
using MexicoPlus.Core;

var failed = 0;
void Check(string name, bool ok) { Console.WriteLine((ok ? "OK    " : "ECHEC ") + name); if (!ok) failed++; }
bool Throws(Action a) { try { a(); return false; } catch (ArgumentException) { return true; } }

Check("virgule décimale", Parsing.Number("3,25", "h") == 3.25);
Check("texte refusé", Throws(() => Parsing.Number("abc", "h")));
Check("NaN refusé", Throws(() => Parsing.Number("NaN", "h")));
var levels = LevelPlanner.Plan(0, 3.2, 3, 0, "Niveau");
Check("noms des niveaux", levels.Select(l => l.Name).SequenceEqual(new[] { "Niveau 00", "Niveau 01", "Niveau 02" }));
Check("altitudes", levels[2].ElevationMeters == 6.4);
Check("hauteur nulle refusée", Throws(() => LevelPlanner.Plan(0, 0, 3, 0, "N")));
Check("entraxes répétés", GridPlanner.ParseSpacings("4;2*5,5").SequenceEqual(new[] { 4.0, 5.5, 5.5 }));
Check("entraxe négatif refusé", Throws(() => GridPlanner.ParseSpacings("-4")));
Check("lettres", GridPlanner.Letters(0) == "A" && GridPlanner.Letters(25) == "Z" && GridPlanner.Letters(26) == "AA");
var grids = GridPlanner.Plan(new[] { 4.0, 5.0 }, new[] { 3.0 }, 1);
Check("nombre d'axes", grids.Count == 5);
Check("géométrie axe 3", grids[2].Name == "3" && grids[2].X1 == 9 && grids[2].Y1 == -1 && grids[2].Y2 == 4);
var numbers = RoomNumbering.Plan(new[]
{
    new RoomInfo(1, "N1", 3, 0, 0, ""),
    new RoomInfo(2, "N0", 0, 5, 9.8, ""),
    new RoomInfo(3, "N0", 0, 1, 10, ""),
    new RoomInfo(4, "N0", 0, 1, 2, "")
}, "P", 0, 1);
Check("ordre des pièces", numbers.Select(n => n.Room.Id).SequenceEqual(new long[] { 3, 2, 4, 1 }));
Check("format des numéros", numbers.Select(n => n.Number).SequenceEqual(new[] { "P001", "P002", "P003", "P101" }));

var osm = "<osm><node id='1' lat='14.000' lon='-17.000'/><node id='2' lat='14.000' lon='-16.999'/><node id='3' lat='14.001' lon='-16.999'/>" +
          "<way id='9'><nd ref='1'/><nd ref='2'/><nd ref='3'/><nd ref='1'/><tag k='building' v='yes'/><tag k='building:levels' v='4'/></way></osm>";
System.IO.MemoryStream Bytes(string t) => new System.IO.MemoryStream(System.Text.Encoding.UTF8.GetBytes(t));
var buildings = OsmReader.Read(Bytes(osm), 6, 1000);
Check("bâtiment OSM", buildings.Count == 1 && buildings[0].Footprint.Count == 3 && buildings[0].Height == 12);
Check("échelle OSM", Math.Abs(buildings[0].Footprint[2][1] - buildings[0].Footprint[1][1] - 111.32) < 0.01);
Check("OSM invalide refusé", Throws(() => OsmReader.Read(Bytes("x"), 6, 1000)));
var mesh = new MeshData();
mesh.AddTriangle(new double[] { 0, 0, 0 }, new double[] { 1, 0, 0 }, new double[] { 0, 1, 2 });
var glb = new System.IO.MemoryStream();
GlbWriter.Write(glb, new[] { mesh });
var raw = glb.ToArray();
var jsonLength = BitConverter.ToInt32(raw, 12);
using (var json = System.Text.Json.JsonDocument.Parse(raw.AsMemory(20, jsonLength)))
    Check("GLB : JSON et longueurs", BitConverter.ToInt32(raw, 8) == raw.Length && jsonLength % 4 == 0 &&
          json.RootElement.GetProperty("buffers")[0].GetProperty("byteLength").GetInt32() == 48);
Check("GLB vide refusé", Throws(() => GlbWriter.Write(new System.IO.MemoryStream(), new MeshData[0])));

string Reply(string input) => "{\"content\":[{\"type\":\"tool_use\",\"name\":\"proposer_plan\",\"input\":" + input + "}]}";
var ai = AiPlan.Parse(Reply("{\"levels\":[{\"name\":\"N1\",\"elevation\":3}],\"walls\":[{\"level\":\"N1\",\"x1\":0,\"y1\":0,\"x2\":5,\"y2\":0,\"height\":3}]}"), new[] { "N0" });
Check("plan IA lu", ai.Levels.Count == 1 && ai.Walls.Count == 1);
Check("niveau IA en double refusé", Throws(() => AiPlan.Parse(Reply("{\"levels\":[{\"name\":\"n0\",\"elevation\":3}]}"), new[] { "N0" })));
Check("niveau IA inconnu refusé", Throws(() => AiPlan.Parse(Reply("{\"walls\":[{\"level\":\"X\",\"x1\":0,\"y1\":0,\"x2\":5,\"y2\":0,\"height\":3}]}"), new[] { "N0" })));
Check("réponse IA illisible refusée", Throws(() => AiPlan.Parse("oops", new string[0])));

var openAi = "{\"choices\":[{\"finish_reason\":\"tool_calls\",\"message\":{\"content\":null,\"tool_calls\":[{\"function\":{\"name\":\"proposer_plan\",\"arguments\":\"{\\\"levels\\\":[{\\\"name\\\":\\\"N2\\\",\\\"elevation\\\":6}]}\"}}]}}]}";
Check("plan format OpenAI lu", AiPlan.Parse(openAi, new string[0]).Levels.Single().ElevationMeters == 6);
Check("choix vide refusé", Throws(() => AiPlan.Parse("{\"choices\":[]}", new string[0])));
foreach (var provider in AiProvider.All)
    using (var body = System.Text.Json.JsonDocument.Parse(provider.Body("", "c", "d")))
        Check("requête " + provider.Id, body.RootElement.GetProperty("model").GetString() == provider.DefaultModel &&
              body.RootElement.GetProperty("tools").GetArrayLength() == 1);

var table = new ReportTable("Métré œuvre (essai)", "Désignation", "Quantité", "PU", "Montant") { QuantityColumn = 1, PriceColumn = 2, TotalColumn = 3 };
for (var i = 0; i < 40; i++) table.Add(new long[] { i }, "Béton <B25> & acier " + i, 2.5, 0.0, 0.0);
using (var file = System.IO.File.Create(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mp.xlsx"))) XlsxWriter.Write(file, table);
using (var file = System.IO.File.Create(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mp.pdf"))) PdfTableWriter.Write(file, table);
Check("ligne mal formée refusée", Throws(() => table.Add(null, "x")));
Check("intersection", Geometry2D.Intersect(0, 0, 4, 0, 2, -1, 2, 1)[0] == 2);
Check("parallèles", Geometry2D.Intersect(0, 0, 4, 0, 0, 1, 4, 1) == null);

Console.WriteLine(failed == 0 ? "Tous les tests réussissent." : failed + " échec(s).");
return failed == 0 ? 0 : 1;
