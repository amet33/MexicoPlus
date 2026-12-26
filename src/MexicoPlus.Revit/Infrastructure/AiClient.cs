using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using MexicoPlus.Core;

namespace MexicoPlus.Revit.Infrastructure
{
    internal static class AiClient
    {
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(180) };
        private static readonly string Folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MexicoPlus");

        /// <summary>Enregistre la clé saisie (chiffrée par Windows) ou relit celle du fournisseur.</summary>
        private static string Key(AiProvider provider, string typed)
        {
            if (!provider.NeedsKey) return null;
            var file = Path.Combine(Folder, "cle-" + provider.Id + ".bin");
            if (!string.IsNullOrWhiteSpace(typed))
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllBytes(file, ProtectedData.Protect(Encoding.UTF8.GetBytes(typed.Trim()), null, DataProtectionScope.CurrentUser));
                return typed.Trim();
            }
            if (!File.Exists(file)) throw new ArgumentException("Saisissez votre clé API pour " + provider.Name + ".");
            try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(file), null, DataProtectionScope.CurrentUser)); }
            catch (CryptographicException) { throw new ArgumentException("Clé enregistrée illisible : saisissez-la de nouveau."); }
        }

        public static string Ask(AiProvider provider, string typedKey, string model, string context, string request)
        {
            var key = Key(provider, typedKey);
            var body = provider.Body(model, context, request);

            try
            {
                return Task.Run(async () =>
                {
                    using var message = new HttpRequestMessage(HttpMethod.Post, provider.Url);
                    if (provider.IsAnthropic)
                    {
                        message.Headers.Add("x-api-key", key);
                        message.Headers.Add("anthropic-version", "2023-06-01");
                    }
                    else if (key != null) message.Headers.Add("Authorization", "Bearer " + key);
                    message.Content = new StringContent(body, Encoding.UTF8, "application/json");
                    using var response = await Http.SendAsync(message);
                    var text = await response.Content.ReadAsStringAsync();
                    if (!response.IsSuccessStatusCode)
                        throw new ArgumentException("Service IA : erreur " + (int)response.StatusCode + ". " +
                            (text.Length > 300 ? text.Substring(0, 300) : text));
                    return text;
                }).GetAwaiter().GetResult();
            }
            catch (HttpRequestException) { throw new ArgumentException(provider.NeedsKey ? "Pas de connexion Internet au service IA." : "Ollama ne répond pas : vérifiez qu'il est lancé."); }
            catch (TaskCanceledException) { throw new ArgumentException("Le service IA ne répond pas."); }
        }
    }
}
