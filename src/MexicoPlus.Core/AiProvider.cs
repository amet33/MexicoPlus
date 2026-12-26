using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

namespace MexicoPlus.Core
{
    public sealed class AiProvider
    {
        private AiProvider(string id, string name, string url, string model, bool needsKey)
        { Id = id; Name = name; Url = url; DefaultModel = model; NeedsKey = needsKey; }

        public string Id { get; }
        public string Name { get; }
        public string Url { get; }
        public string DefaultModel { get; }
        public bool NeedsKey { get; }
        public bool IsAnthropic => Id == "claude";

        public static IReadOnlyList<AiProvider> All { get; } = new[]
        {
            new AiProvider("gemini", "Google Gemini (offre gratuite)", "https://generativelanguage.googleapis.com/v1beta/openai/chat/completions", "gemini-3.8-flash", true),
            new AiProvider("groq", "Groq (offre gratuite)", "https://api.groq.com/openai/v1/chat/completions", "openai/gpt-oss-120b", true),
            new AiProvider("mistral", "Mistral (offre gratuite)", "https://api.mistral.ai/v1/chat/completions", "mistral-small-latest", true),
            new AiProvider("openrouter", "OpenRouter (modèles gratuits)", "https://openrouter.ai/api/v1/chat/completions", "openrouter/free", true),
            new AiProvider("ollama", "Ollama (local, hors ligne)", "http://localhost:11434/v1/chat/completions", "qwen3", false),
            new AiProvider("claude", "Claude (payant)", "https://api.anthropic.com/v1/messages", "claude-sonnet-5-6", true)
        };

        public static AiProvider ByName(string name) =>
            All.FirstOrDefault(p => p.Name == name) ?? throw new ArgumentException("Fournisseur IA inconnu.");

        public string Body(string model, string context, string request)
        {
            var system = "Tu assistes un projeteur dans Revit. Unités : mètres. Réponds en français et appelle l'outil " +
                         AiPlan.ToolName + ". Tu peux seulement créer des niveaux et des murs droits. " + context;
            var description = "Propose les éléments à créer, après validation par l'utilisateur.";
            var user = new JsonObject { ["role"] = "user", ["content"] = request };
            var body = new JsonObject { ["model"] = string.IsNullOrWhiteSpace(model) ? DefaultModel : model.Trim() };
            if (IsAnthropic)
            {
                body["max_tokens"] = 16000;
                body["system"] = system;
                body["tools"] = new JsonArray(new JsonObject
                { ["name"] = AiPlan.ToolName, ["description"] = description, ["input_schema"] = JsonNode.Parse(AiPlan.ToolSchema) });
                body["messages"] = new JsonArray(user);
            }
            else
            {
                body["max_tokens"] = 4000;
                body["tools"] = new JsonArray(new JsonObject
                {
                    ["type"] = "function",
                    ["function"] = new JsonObject
                    { ["name"] = AiPlan.ToolName, ["description"] = description, ["parameters"] = JsonNode.Parse(AiPlan.ToolSchema) }
                });
                body["messages"] = new JsonArray(new JsonObject { ["role"] = "system", ["content"] = system }, user);
            }
            return body.ToJsonString();
        }
    }
}
