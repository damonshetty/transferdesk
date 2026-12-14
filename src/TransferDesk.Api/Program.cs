using System.ClientModel;
using Azure.AI.OpenAI;
using Microsoft.Extensions.AI;
using TransferDesk.Api;
using TransferDesk.Api.Data;
using TransferDesk.Api.Logging;
using TransferDesk.Core;
using TransferDesk.Core.Desk;
using TransferDesk.Core.Drafting;
using TransferDesk.Core.Generation;
using TransferDesk.Core.Governance;
using TransferDesk.Core.Privacy;
using TransferDesk.Core.Versioning;
using TransferDesk.Ml;

var builder = WebApplication.CreateBuilder(args);

if (args.Contains("--draft-eval"))
{
    Console.WriteLine(await DraftEvalCommand.ExecuteAsync(builder.Configuration));
    return;
}

builder.Logging.ClearProviders();
builder.Logging.AddProvider(new MaskingLoggerProvider());

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins("http://localhost:4200").AllowAnyHeader().AllowAnyMethod());
});

builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddSingleton<DraftSpend>();
builder.Services.AddSingleton(sp => EvalClients.Describe(sp.GetRequiredService<IConfiguration>()));
builder.Services.AddSingleton(_ => VersionSet.Load());
builder.Services.AddSingleton(sp =>
{
    var configuration = sp.GetRequiredService<IConfiguration>();
    var connectionString = configuration.GetConnectionString("App") ?? "Data Source=transferdesk.db";
    return new SqliteDeskStore(connectionString);
});
builder.Services.AddSingleton(sp =>
{
    var training = CaseGenerator.Generate(
        Seeds.PerReasonTraining,
        Seeds.TrainingSeed,
        Seeds.FixedAsOf,
        TransferDesk.Core.Domain.CaseProfile.Training);
    return StuckReasonClassifier.Train(training);
});

var drafterMode = builder.Configuration["Drafter:Mode"] ?? DrafterFactory.TemplateMode;
if (string.Equals(drafterMode, DrafterFactory.AzureOpenAiMode, StringComparison.OrdinalIgnoreCase))
{
    var endpoint = builder.Configuration["AzureOpenAI:Endpoint"];
    var deployment = builder.Configuration["AzureOpenAI:Deployment"];
    var apiKey = Environment.GetEnvironmentVariable("AZURE_OPENAI_API_KEY");
    if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(deployment) || string.IsNullOrWhiteSpace(apiKey))
    {
        throw new InvalidOperationException(
            "Drafter mode AzureOpenAI needs AzureOpenAI:Endpoint, AzureOpenAI:Deployment and the AZURE_OPENAI_API_KEY environment variable. The key is not read from configuration.");
    }

    var azure = new AzureOpenAIClient(new Uri(endpoint), new ApiKeyCredential(apiKey));
    builder.Services.AddSingleton<IChatClient>(azure.GetChatClient(deployment).AsIChatClient());
}
else if (string.Equals(drafterMode, DrafterFactory.OllamaMode, StringComparison.OrdinalIgnoreCase))
{
    var endpoint = builder.Configuration["Ollama:Endpoint"] ?? "http://localhost:11434";
    var model = builder.Configuration["Ollama:Model"] ?? "llama3.2";
    builder.Services.AddHttpClient("ollama", client =>
    {
        var root = endpoint.TrimEnd('/') + "/";
        client.BaseAddress = new Uri(root);
        client.Timeout = TimeSpan.FromMinutes(2);
    });
    builder.Services.AddSingleton<IChatClient>(sp =>
    {
        var http = sp.GetRequiredService<IHttpClientFactory>().CreateClient("ollama");
        return new OllamaChatClient(http, model);
    });
}

var chatMode = string.Equals(drafterMode, DrafterFactory.AzureOpenAiMode, StringComparison.OrdinalIgnoreCase)
    || string.Equals(drafterMode, DrafterFactory.OllamaMode, StringComparison.OrdinalIgnoreCase);
if (chatMode)
{
    builder.Services.AddSingleton(sp =>
    {
        var log = sp.GetRequiredService<ILoggerFactory>().CreateLogger("TransferDesk.Drafter");
        return EvalClients.HostForMode(
            sp.GetRequiredService<IConfiguration>(),
            sp.GetRequiredService<DraftSpend>(),
            sp.GetRequiredService<IClock>(),
            message => log.LogInformation("{DraftUsage}", message))
            ?? throw new InvalidOperationException("A chat drafter needs a cost host.");
    });
}

builder.Services.AddSingleton<IActionDrafter>(sp =>
{
    var versions = sp.GetRequiredService<VersionSet>();
    var prompt = File.ReadAllText(VersionSet.Locate("prompts/transfer-chase-v1.md"));
    IChatClient? client = null;
    string? modelId = null;
    DraftHost? host = null;
    if (chatMode)
    {
        client = sp.GetRequiredService<IChatClient>();
        host = sp.GetRequiredService<DraftHost>();
        modelId = string.Equals(drafterMode, DrafterFactory.OllamaMode, StringComparison.OrdinalIgnoreCase)
            ? builder.Configuration["Ollama:Model"]
            : builder.Configuration["AzureOpenAI:Deployment"];
    }

    return DrafterFactory.Create(drafterMode, client, versions, prompt, modelId, host);
});

builder.Services.AddSingleton<DeskAssembler>();
builder.Services.AddSingleton<DeskRuntime>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<DeskRuntime>());

var app = builder.Build();
app.UseCors();

// Serve the built Angular app (copied to wwwroot in the container image) from the same origin as the API.
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/health", () => Results.Ok(new { status = "ok", name = AppBranding.Name }));

app.MapGet("/api/branding", () => new
{
    name = AppBranding.Name,
    tagline = AppBranding.Tagline,
    disclaimer = AppBranding.Disclaimer
});

app.MapGet("/api/versions", (VersionSet versions) => new
{
    promptVersion = versions.PromptVersion,
    modelVersion = versions.ModelVersion,
    rulesVersion = versions.RulesVersion,
    drafterVersion = versions.DrafterVersion,
    mode = drafterMode
});

app.MapGet("/api/drafter", (DrafterOptions options, DraftSpend spend, IClock clock) =>
{
    var snapshot = spend.Snapshot(DateOnly.FromDateTime(clock.UtcNow));
    return new
    {
        mode = options.Mode,
        serving = options.Serving,
        hostedConfigured = options.HostedConfigured,
        pricesConfigured = options.PricesConfigured,
        inputUsdPerMillion = options.InputUsdPerMillion,
        outputUsdPerMillion = options.OutputUsdPerMillion,
        dailyCostCapUsd = options.DailyCostCapUsd,
        capApplies = options.CapApplies,
        estimatedCostUsdToday = snapshot.EstimatedCostUsd,
        inputTokensToday = snapshot.InputTokens,
        outputTokensToday = snapshot.OutputTokens,
        modelCallsToday = snapshot.ModelCalls,
        unpricedCallsToday = snapshot.UnpricedCalls,
        guardFallbacksToday = snapshot.GuardFallbacks,
        capFallbacksToday = snapshot.CapFallbacks,
        note = options.Note
    };
});

app.MapGet("/api/scorecard", (DeskRuntime runtime) =>
    runtime.Scorecard is null ? Results.StatusCode(StatusCodes.Status503ServiceUnavailable) : Results.Ok(runtime.Scorecard));

app.MapGet("/api/draft-eval", (DeskRuntime runtime) =>
    runtime.DraftComparison is null ? Results.StatusCode(StatusCodes.Status503ServiceUnavailable) : Results.Ok(runtime.DraftComparison));

app.MapGet("/api/model-comparison", async (string? mode, VersionSet versions, IConfiguration configuration, CancellationToken ct) =>
{
    if (mode is not null && mode is not ("recorded" or "live"))
    {
        return Results.ValidationProblem(new Dictionary<string, string[]> { ["mode"] = ["Mode must be recorded or live."] });
    }

    var live = string.Equals(mode, "live", StringComparison.OrdinalIgnoreCase)
        ? ComparisonLive.FromEnvironment(configuration)
        : new ComparisonLiveSources();
    return Results.Ok(await ModelComparison.RunAsync(mode, versions, live, ct));
});

app.MapGet("/api/history", (VersionSet versions, DeskRuntime runtime) =>
{
    if (runtime.Scorecard is null || runtime.DraftComparison is null)
    {
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }

    var views = PromotionHistory.Present(versions, PromotionHistory.Load(), record =>
        HistoryEval.For(record, versions, runtime.Scorecard, runtime.DraftComparison));
    return Results.Ok(new
    {
        promotionRule = PromotionRule.Text,
        records = views
    });
});

app.MapGet("/api/docs/{name}", (string name) =>
{
    var relative = name switch
    {
        "model-card" => "docs/MODEL_CARD.md",
        "risk-register" => "docs/RISK_REGISTER.md",
        "adr" => "docs/ADR-001-rules-ml-llm.md",
        _ => null
    };
    if (relative is null)
    {
        return Results.NotFound();
    }

    var path = VersionSet.Locate(relative);
    return Results.Text(File.ReadAllText(path), "text/plain; charset=utf-8");
});

app.MapGet("/api/cases", (SqliteDeskStore store, IClock clock) =>
    DeskMapper.Queue(store.List(), clock.UtcNow));

app.MapGet("/api/cases/{id}", (string id, SqliteDeskStore store, IClock clock) =>
{
    var stored = store.Get(id);
    return stored is null ? Results.NotFound() : Results.Ok(DeskMapper.Detail(stored, clock.UtcNow));
});

app.MapGet("/api/governance", (SqliteDeskStore store) =>
    store.ListGovernance().Select(DeskMapper.Governance));

app.MapPost("/api/cases/{id}/decisions", (string id, DecisionRequest request, SqliteDeskStore store, IClock clock, ILogger<Program> logger) =>
{
    var reviewer = (request.Reviewer ?? "").Trim();
    if (reviewer.Length < 2 || reviewer.Length > 80)
    {
        return Results.BadRequest(new { error = "Enter the reviewer name (2–80 characters)." });
    }

    var decision = (request.Decision ?? "").Trim();
    if (decision is not ("Approved" or "Edited" or "Rejected"))
    {
        return Results.BadRequest(new { error = "Decision must be Approved, Edited or Rejected." });
    }

    if (decision == "Rejected" && string.IsNullOrWhiteSpace(request.Note))
    {
        return Results.BadRequest(new { error = "A rejection needs a note." });
    }

    if (decision == "Edited" && string.IsNullOrWhiteSpace(request.EditedBody))
    {
        return Results.BadRequest(new { error = "An edit needs the revised text." });
    }

    var stored = store.Get(id);
    if (stored is null)
    {
        return Results.NotFound();
    }

    if (!string.Equals(stored.Status, "Open", StringComparison.Ordinal))
    {
        return Results.Conflict(new { error = "This case already has a decision." });
    }

    var note = PiiMasker.Mask(request.Note);
    var reviewerMasked = PiiMasker.Mask(reviewer);
    var body = decision == "Edited" ? PiiMasker.Mask(request.EditedBody) : stored.Draft.Body;
    var evidenceIds = string.Join(",", stored.Draft.Citations);

    store.AppendGovernance(new GovernanceEntry
    {
        OccurredUtc = clock.UtcNow,
        CaseId = stored.Case.Id,
        ModelVersion = stored.Classification.ModelVersion,
        PromptVersion = stored.Draft.PromptVersion,
        RulesVersion = stored.Classification.RulesVersion,
        DrafterVersion = stored.Draft.DrafterVersion,
        EvidenceIds = evidenceIds,
        Decision = decision,
        Reviewer = reviewerMasked,
        Action = stored.Draft.Action,
        DraftText = body,
        Note = string.IsNullOrWhiteSpace(note) ? null : note
    });

    stored.Status = decision;
    stored.SubmittedBody = body;
    stored.Reviewer = reviewerMasked;
    stored.DecisionNote = string.IsNullOrWhiteSpace(note) ? null : note;
    store.Save(stored);

    logger.LogInformation(
        "Decision {Decision} recorded for {CaseId} by {Reviewer}. Note: {Note}",
        decision,
        stored.Case.Id,
        reviewerMasked,
        note);

    return Results.Ok(DeskMapper.Detail(stored, clock.UtcNow));
});

// Client-side routes (for example /governance) fall back to the Angular shell.
app.MapFallbackToFile("index.html");

app.Run();

public partial class Program;

public sealed record DecisionRequest(string? Decision, string? Reviewer, string? Note, string? EditedBody);
