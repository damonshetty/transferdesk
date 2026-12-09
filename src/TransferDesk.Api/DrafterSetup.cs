using System.ClientModel;
using Azure.AI.OpenAI;
using Microsoft.Extensions.AI;
using TransferDesk.Core.Desk;
using TransferDesk.Core.Drafting;
using TransferDesk.Ml;

namespace TransferDesk.Api;

public sealed record DrafterOptions(
    string Mode,
    string Serving,
    bool HostedConfigured,
    bool PricesConfigured,
    decimal? InputUsdPerMillion,
    decimal? OutputUsdPerMillion,
    decimal? DailyCostCapUsd,
    bool CapApplies,
    string Note);

public sealed class EvalClients : IDisposable
{
    private readonly HttpClient? _ollamaHttp;
    private readonly IDisposable? _ownedAzure;

    private EvalClients(HttpClient? ollamaHttp, IDisposable? ownedAzure)
    {
        _ollamaHttp = ollamaHttp;
        _ownedAzure = ownedAzure;
    }

    public DraftEvalRequest Request { get; private init; } = new();

    public static EvalClients Create(
        IConfiguration configuration,
        DraftSpend spend,
        IClock clock,
        Action<string>? log,
        IChatClient? existingClient,
        DraftHost? existingHost)
    {
        var evaluate = configuration.GetValue("Drafter:EvaluateProviders", false);
        if (!evaluate)
        {
            return new EvalClients(null, null)
            {
                Request = new DraftEvalRequest
                {
                    OllamaSkipNote = "Provider eval is off.",
                    AzureSkipNote = "Provider eval is off."
                }
            };
        }

        var mode = configuration["Drafter:Mode"] ?? DrafterFactory.TemplateMode;
        HttpClient? http = null;
        IChatClient? ollama = null;
        DraftHost? ollamaHost = null;
        if (string.Equals(mode, DrafterFactory.OllamaMode, StringComparison.OrdinalIgnoreCase) && existingClient is not null)
        {
            ollama = existingClient;
            ollamaHost = existingHost;
        }
        else
        {
            var endpoint = configuration["Ollama:Endpoint"] ?? "http://localhost:11434";
            var model = configuration["Ollama:Model"] ?? "llama3.2";
            http = new HttpClient
            {
                BaseAddress = new Uri(endpoint.TrimEnd('/') + "/"),
                Timeout = TimeSpan.FromMinutes(2)
            };
            ollama = new OllamaChatClient(http, model);
            ollamaHost = DraftHost.ForLocal(model, new DraftSpend(), clock, log);
        }

        IChatClient? azure = null;
        DraftHost? azureHost = null;
        IDisposable? ownedAzure = null;
        string? azureSkip = null;
        var endpointAzure = configuration["AzureOpenAI:Endpoint"];
        var deployment = configuration["AzureOpenAI:Deployment"];
        var apiKey = Environment.GetEnvironmentVariable("AZURE_OPENAI_API_KEY");
        if (string.Equals(mode, DrafterFactory.AzureOpenAiMode, StringComparison.OrdinalIgnoreCase) && existingClient is not null)
        {
            azure = existingClient;
            azureHost = existingHost;
        }
        else if (!string.IsNullOrWhiteSpace(endpointAzure)
            && !string.IsNullOrWhiteSpace(deployment)
            && !string.IsNullOrWhiteSpace(apiKey))
        {
            var client = new AzureOpenAIClient(new Uri(endpointAzure), new ApiKeyCredential(apiKey));
            azure = client.GetChatClient(deployment).AsIChatClient();
            ownedAzure = client as IDisposable;
            azureHost = DraftHost.ForAzure(deployment, ReadPrices(configuration), ReadCap(configuration), spend, clock, log);
        }
        else
        {
            azureSkip = "Azure OpenAI is not configured.";
        }

        return new EvalClients(http, ownedAzure)
        {
            Request = new DraftEvalRequest
            {
                Ollama = ollama,
                OllamaModel = configuration["Ollama:Model"] ?? "llama3.2",
                OllamaHost = ollamaHost,
                Azure = azure,
                AzureModel = deployment,
                AzureHost = azureHost,
                AzureSkipNote = azureSkip
            }
        };
    }

    public void Dispose()
    {
        _ollamaHttp?.Dispose();
        _ownedAzure?.Dispose();
    }

    public static DrafterOptions Describe(IConfiguration configuration)
    {
        var mode = configuration["Drafter:Mode"] ?? DrafterFactory.TemplateMode;
        var prices = ReadPrices(configuration);
        var cap = ReadCap(configuration);
        var azureReady = !string.IsNullOrWhiteSpace(configuration["AzureOpenAI:Endpoint"])
            && !string.IsNullOrWhiteSpace(configuration["AzureOpenAI:Deployment"])
            && !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AZURE_OPENAI_API_KEY"));
        var hosted = string.Equals(mode, DrafterFactory.AzureOpenAiMode, StringComparison.OrdinalIgnoreCase);
        var local = string.Equals(mode, DrafterFactory.OllamaMode, StringComparison.OrdinalIgnoreCase);
        var capApplies = hosted && cap is > 0;
        var serving = "Template";
        var note = "The hosted model is off. Drafts use the template. Estimated cost is 0 because no model is called. The total resets when the process starts.";
        if (local)
        {
            serving = "Ollama";
            note = "Ollama is serving drafts. Token counts come from the local server. No hosted price is applied, so the estimated cost stays 0. The total resets when the process starts.";
        }
        else if (hosted && prices is null && capApplies)
        {
            serving = "Template";
            note = "Azure OpenAI is configured, but token prices are not set. The template is used so an unpriced call cannot pass the daily cap. No model call is made.";
        }
        else if (hosted)
        {
            serving = "Azure OpenAI";
            note = "Azure OpenAI is serving drafts. Estimated cost uses the input and output prices from the environment. It is not a published rate card. The total resets when the process starts.";
        }

        return new DrafterOptions(
            mode,
            serving,
            hosted && azureReady,
            prices is not null,
            prices?.InputUsdPerMillion,
            prices?.OutputUsdPerMillion,
            cap,
            capApplies,
            note);
    }

    public static TokenPrices? ReadPrices(IConfiguration configuration)
    {
        var input = configuration.GetValue<decimal?>("AzureOpenAI:InputUsdPerMillion");
        var output = configuration.GetValue<decimal?>("AzureOpenAI:OutputUsdPerMillion");
        if (input is null || output is null)
        {
            return null;
        }

        return new TokenPrices(input.Value, output.Value);
    }

    public static decimal? ReadCap(IConfiguration configuration) =>
        configuration.GetValue<decimal?>("Drafter:DailyCostCapUsd") ?? 1.0m;

    public static DraftHost? HostForMode(IConfiguration configuration, DraftSpend spend, IClock clock, Action<string>? log)
    {
        var mode = configuration["Drafter:Mode"] ?? DrafterFactory.TemplateMode;
        if (string.Equals(mode, DrafterFactory.OllamaMode, StringComparison.OrdinalIgnoreCase))
        {
            return DraftHost.ForLocal(configuration["Ollama:Model"] ?? "llama3.2", spend, clock, log);
        }

        if (string.Equals(mode, DrafterFactory.AzureOpenAiMode, StringComparison.OrdinalIgnoreCase))
        {
            return DraftHost.ForAzure(
                configuration["AzureOpenAI:Deployment"] ?? "AzureOpenAI",
                ReadPrices(configuration),
                ReadCap(configuration),
                spend,
                clock,
                log);
        }

        return null;
    }
}
