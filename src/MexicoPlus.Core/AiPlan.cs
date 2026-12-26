using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace MexicoPlus.Core
{
    public sealed class WallSpec
    {
        public WallSpec(string level, double x1, double y1, double x2, double y2, double height)
        { Level = level; X1 = x1; Y1 = y1; X2 = x2; Y2 = y2; Height = height; }
        public string Level { get; }
        public double X1 { get; }
        public double Y1 { get; }
        public double X2 { get; }
        public double Y2 { get; }
        public double Height { get; }
    }

    /// <summary>Actions autorisées pour l'IA : création seule, aucune suppression ni modification.</summary>
    public sealed class AiPlan
    {
        public List<LevelSpec> Levels { get; } = new List<LevelSpec>();
        public List<WallSpec> Walls { get; } = new List<WallSpec>();
        public string Message { get; private set; } = "";

        public const string ToolName = "proposer_plan";
        public const string ToolSchema = @"{""type"":""object"",""properties"":{
""levels"":{""type"":""array"",""items"":{""type"":""object"",""properties"":{""name"":{""type"":""string""},""elevation"":{""type"":""number""}},""required"":[""name"",""elevation""]}},
""walls"":{""type"":""array"",""items"":{""type"":""object"",""properties"":{""level"":{""type"":""string""},""x1"":{""type"":""number""},""y1"":{""type"":""number""},""x2"":{""type"":""number""},""y2"":{""type"":""number""},""height"":{""type"":""number""}},""required"":[""level"",""x1"",""y1"",""x2"",""y2"",""height""]}}}}";

        /// <summary>Valide la réponse de l'API Messages. Les longueurs sont en mètres.</summary>
        public static AiPlan Parse(string response, IEnumerable<string> existingLevels)
        {
            var plan = new AiPlan();
            var names = new HashSet<string>(existingLevels, StringComparer.OrdinalIgnoreCase);
            try
            {
                using var doc = JsonDocument.Parse(response);
                foreach (var input in Inputs(doc.RootElement, plan))
                {
                    foreach (var l in Items(input, "levels"))
                    {
                        var name = (l.GetProperty("name").GetString() ?? "").Trim();
                        if (name.Length == 0 || !names.Add(name)) throw new ArgumentException("Niveau vide ou déjà existant : " + name);
                        plan.Levels.Add(new LevelSpec(name, Value(l, "elevation", -100, 1000)));
                    }
                    foreach (var w in Items(input, "walls"))
                    {
                        var wall = new WallSpec((w.GetProperty("level").GetString() ?? "").Trim(),
                            Value(w, "x1", -1000, 1000), Value(w, "y1", -1000, 1000),
                            Value(w, "x2", -1000, 1000), Value(w, "y2", -1000, 1000), Value(w, "height", 0.1, 50));
                        if (Math.Sqrt(Math.Pow(wall.X2 - wall.X1, 2) + Math.Pow(wall.Y2 - wall.Y1, 2)) < 0.1)
                            throw new ArgumentException("Mur trop court proposé par l'IA.");
                        plan.Walls.Add(wall);
                    }
                }
            }
            catch (Exception ex) when (ex is JsonException || ex is InvalidOperationException || ex is KeyNotFoundException || ex is IndexOutOfRangeException || ex is FormatException)
            {
                throw new ArgumentException("Réponse de l'IA illisible.");
            }
            var unknown = plan.Walls.FirstOrDefault(w => !names.Contains(w.Level));
            if (unknown != null) throw new ArgumentException("Niveau inconnu : " + unknown.Level);
            if (plan.Levels.Count + plan.Walls.Count > 500) throw new ArgumentException("Plus de 500 éléments demandés.");
            return plan;
        }

        /// <summary>Arguments de l'outil, au format Anthropic ou compatible OpenAI.</summary>
        private static List<JsonElement> Inputs(JsonElement root, AiPlan plan)
        {
            var inputs = new List<JsonElement>();
            if (root.TryGetProperty("choices", out var choices))
            {
                var choice = choices[0];
                if (Text(choice, "finish_reason") == "length") throw new ArgumentException("Réponse de l'IA tronquée : réduisez la demande.");
                var message = choice.GetProperty("message");
                plan.Message = Text(message, "content");
                if (message.TryGetProperty("tool_calls", out var calls) && calls.ValueKind == JsonValueKind.Array)
                    foreach (var call in calls.EnumerateArray())
                    {
                        var function = call.GetProperty("function");
                        if (Text(function, "name") != ToolName) continue;
                        using var arguments = JsonDocument.Parse(Text(function, "arguments"));
                        inputs.Add(arguments.RootElement.Clone());
                    }
                return inputs;
            }
            if (Text(root, "stop_reason") == "max_tokens") throw new ArgumentException("Réponse de l'IA tronquée : réduisez la demande.");
            foreach (var block in root.GetProperty("content").EnumerateArray())
            {
                var type = Text(block, "type");
                if (type == "text") plan.Message += Text(block, "text");
                if (type == "tool_use" && Text(block, "name") == ToolName) inputs.Add(block.GetProperty("input"));
            }
            return inputs;
        }

        private static string Text(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : "";

        private static IEnumerable<JsonElement> Items(JsonElement input, string name) =>
            input.TryGetProperty(name, out var a) ? a.EnumerateArray().ToList() : new List<JsonElement>();

        private static double Value(JsonElement e, string name, double min, double max)
        {
            var v = e.GetProperty(name).GetDouble();
            if (v < min || v > max) throw new ArgumentException(name + " hors limites : " + v);
            return v;
        }
    }
}
