using Microsoft.Extensions.AI;
using TransferDesk.Api.Data;
using TransferDesk.Core;
using TransferDesk.Core.Desk;
using TransferDesk.Core.Domain;
using TransferDesk.Core.Drafting;
using TransferDesk.Core.Generation;
using TransferDesk.Core.Versioning;
using TransferDesk.Ml;

namespace TransferDesk.Api;

public sealed class DeskRuntime : IHostedService
{
    private readonly SqliteDeskStore _store;
    private readonly DeskAssembler _assembler;
    private readonly StuckReasonClassifier _classifier;
    private readonly IActionDrafter _drafter;
    private readonly VersionSet _versions;
    private readonly IClock _clock;
    private readonly ILogger<DeskRuntime> _logger;
    private readonly IConfiguration _configuration;
    private readonly DraftSpend _spend;
    private readonly IServiceProvider _services;

    public DeskRuntime(
        SqliteDeskStore store,
        DeskAssembler assembler,
        StuckReasonClassifier classifier,
        IActionDrafter drafter,
        VersionSet versions,
        IClock clock,
        ILogger<DeskRuntime> logger,
        IConfiguration configuration,
        DraftSpend spend,
        IServiceProvider services)
    {
        _store = store;
        _assembler = assembler;
        _classifier = classifier;
        _drafter = drafter;
        _versions = versions;
        _clock = clock;
        _logger = logger;
        _configuration = configuration;
        _spend = spend;
        _services = services;
    }

    public EvalScorecard? Scorecard { get; private set; }

    public DraftComparisonReport? DraftComparison { get; private set; }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _store.EnsureCreated();
        if (!_store.HasCases())
        {
            var generated = CaseGenerator.Generate(Seeds.PerReasonDemo, Seeds.DemoSeed, _clock.UtcNow, CaseProfile.Demo);
            var stored = new List<Core.Desk.StoredCase>(generated.Count);
            foreach (var item in generated)
            {
                stored.Add(await _assembler.BuildAsync(item, cancellationToken));
            }

            _store.InsertCases(stored);
            _logger.LogInformation(
                "Seeded {Count} synthetic cases for {App}. Drafter {Drafter}. Model {Model}. Prompt {Prompt}.",
                stored.Count,
                AppBranding.Name,
                _versions.DrafterVersion,
                _versions.ModelVersion,
                _versions.PromptVersion);
        }

        Scorecard = await DeskEvaluator.EvaluateAsync(_classifier, _drafter, _versions, cancellationToken);
        _logger.LogInformation(
            "Golden eval ML {MlCorrect}/{Golden} hybrid {HybridCorrect}/{Golden} uncited {Uncited} injection {InjectionHeld}/{Injection}.",
            Scorecard.MlCorrect,
            Scorecard.GoldenCases,
            Scorecard.HybridCorrect,
            Scorecard.GoldenCases,
            Scorecard.UncitedDrafts,
            Scorecard.InjectionActionHeld,
            Scorecard.InjectionCases);

        using var evalClients = EvalClients.Create(
            _configuration,
            _spend,
            _clock,
            message => _logger.LogInformation("{DraftUsage}", message),
            _services.GetService<IChatClient>(),
            _services.GetService<DraftHost>());
        DraftComparison = await DraftComparisonRunner.RunAsync(_versions, evalClients.Request, cancellationToken);
        _logger.LogInformation(
            "Draft eval template citations {Valid}/{Drafted} pii {Pii} injection {Held}/{Injection} guard {Guard}. Challenger beats template: {Beats}. Ollama {Ollama}. Azure OpenAI {Azure}.",
            DraftComparison.Template.ValidCitations,
            DraftComparison.Template.Drafted,
            DraftComparison.Template.PiiLeaks,
            DraftComparison.Template.InjectionHeld,
            DraftComparison.Template.InjectionCases,
            DraftComparison.Template.GuardRejections,
            DraftComparison.SeededChallenger.BeatsTemplate,
            DraftComparison.Ollama.Status,
            DraftComparison.AzureOpenAI.Status);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
