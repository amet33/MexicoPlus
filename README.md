# MEXICO PLUS BIM TOOLS
Plugin libre et gratuit (MIT) pour Revit 2025 et 2027. Le nom et le logo Mexico Plus restent la propriété de Mexico Plus.

## Obtenir le Setup.exe
1. Créer un dépôt sur github.com et y envoyer tout le contenu de ce dossier (GitHub Desktop conseillé, il conserve `.github`).
2. Onglet Actions, exécution « Setup.exe », section Artifacts : télécharger.

## Installer
Fermer Revit, lancer le Setup, ouvrir Revit, « Toujours charger ». Les fonctions hors IA marchent hors ligne.

## Pilotage par IA
| Fournisseur | Clé à créer sur |
|---|---|
| Google Gemini | aistudio.google.com |
| Groq | console.groq.com |
| Mistral | console.mistral.ai |
| OpenRouter | openrouter.ai |
| Claude (payant) | console.anthropic.com |
| Ollama (aucune clé) | ollama.com, puis `ollama pull qwen3` |

Les offres gratuites ont des quotas, changent souvent et peuvent réutiliser vos données pour l'entraînement : ne pas envoyer de données confidentielles. Le champ « Modèle » permet de remplacer un modèle retiré. Ollama travaille hors ligne et demande un PC puissant.
