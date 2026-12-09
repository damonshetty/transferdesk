using Microsoft.Extensions.AI;
using TransferDesk.Core.Versioning;

namespace TransferDesk.Core.Drafting;

public static class DrafterFactory
{
    public const string TemplateMode = "Template";
    public const string AzureOpenAiMode = "AzureOpenAI";
    public const string OllamaMode = "Ollama";

    public static IActionDrafter Create(
        string? mode,
        IChatClient? client,
        VersionSet versions,
        string promptText,
        string? modelId,
        DraftHost? host = null)
    {
        if (string.Equals(mode, AzureOpenAiMode, StringComparison.OrdinalIgnoreCase)
            || string.Equals(mode, OllamaMode, StringComparison.OrdinalIgnoreCase))
        {
            if (client is null)
            {
                throw new InvalidOperationException($"{mode} requires an IChatClient. Refusing to draft without one.");
            }

            return new ChatClientDrafter(
                client,
                versions,
                promptText,
                string.IsNullOrWhiteSpace(modelId) ? mode! : modelId,
                host);
        }

        return new TemplateDrafter(versions);
    }
}
