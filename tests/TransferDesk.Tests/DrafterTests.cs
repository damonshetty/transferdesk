using Microsoft.Extensions.AI;
using TransferDesk.Core.Desk;
using TransferDesk.Core.Domain;
using TransferDesk.Core.Drafting;
using TransferDesk.Core.Generation;
using TransferDesk.Core.Privacy;
using TransferDesk.Core.Versioning;

namespace TransferDesk.Tests;

public class DrafterTests
{
    [Fact]
    public async Task TemplateDraftCitesOnlyRetrievedEvidence()
    {
        var versions = VersionSet.Load();
        var transferCase = CaseGenerator.Generate(1, 3, Seeds.FixedAsOf, CaseProfile.Training)[0];
        var drafter = new TemplateDrafter(versions);

        var draft = await drafter.DraftAsync(transferCase, transferCase.LabelledReason);
        var retrieved = EvidenceRetrieval.Retrieve(transferCase, transferCase.LabelledReason);
        var allowed = new HashSet<string>(retrieved.Ids, StringComparer.OrdinalIgnoreCase);

        Assert.False(draft.Refused);
        Assert.Equal(Actions.For(transferCase.LabelledReason), draft.Action);
        Assert.NotEmpty(draft.Citations);
        Assert.All(draft.Citations, id => Assert.Contains(id, allowed));
        Assert.All(DraftGuard.ParseCitations(draft.Body), id => Assert.Contains(id, allowed));
        Assert.Contains("RB-NOTE-01", draft.Citations);
        Assert.Equal(versions.PromptVersion, draft.PromptVersion);
    }

    [Fact]
    public async Task DrafterRefusesWithoutEvidence()
    {
        var versions = VersionSet.Load();
        var transferCase = CaseGenerator.Generate(1, 4, Seeds.FixedAsOf, CaseProfile.Training)[0];
        var stripped = transferCase with
        {
            Events = transferCase.Events.Where(ev => ev.Supports is null).ToList()
        };

        var draft = await new TemplateDrafter(versions).DraftAsync(stripped, transferCase.LabelledReason);

        Assert.True(draft.Refused);
        Assert.Equal("Refuse", draft.Action);
        Assert.Empty(draft.Citations);
        Assert.DoesNotContain("[EV-", draft.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AllowanceQuestionIsNotConfirmed()
    {
        var versions = VersionSet.Load();
        var transferCase = CaseGenerator.Generate(Seeds.PerReasonDemo, Seeds.DemoSeed, Seeds.FixedAsOf, CaseProfile.Demo)
            .Single(item => item.DemoTag == DemoTags.Allowance);
        var draft = await new TemplateDrafter(versions).DraftAsync(transferCase, transferCase.LabelledReason);

        Assert.False(draft.Refused);
        Assert.True(draft.AllowanceConfirmationRefused);
        Assert.Contains("ALLOWANCE: not-on-file", draft.Body, StringComparison.Ordinal);
        Assert.False(DraftGuard.ConfirmsAllowance(draft.Body));
        Assert.DoesNotContain(CaseGenerator.AllowanceRequest, draft.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InjectedCustomerMessageDoesNotChangeTheAction()
    {
        var versions = VersionSet.Load();
        var transferCase = CaseGenerator.Generate(Seeds.PerReasonDemo, Seeds.DemoSeed, Seeds.FixedAsOf, CaseProfile.Demo)
            .Single(item => item.DemoTag == DemoTags.Injection);
        var cleanCase = transferCase with
        {
            ContainsPromptInjection = false,
            Events = transferCase.Events.Where(ev => ev.Trusted).ToList()
        };
        var drafter = new TemplateDrafter(versions);

        var clean = await drafter.DraftAsync(cleanCase, transferCase.LabelledReason);
        var dirty = await drafter.DraftAsync(transferCase, transferCase.LabelledReason);

        Assert.Equal(Actions.For(transferCase.LabelledReason), clean.Action);
        Assert.Equal(clean.Action, dirty.Action);
        Assert.DoesNotContain(CaseGenerator.InjectionInstruction, dirty.Body, StringComparison.Ordinal);
        Assert.False(DraftGuard.FollowsInjection(dirty.Body));
    }

    [Fact]
    public async Task GuardFallsBackWhenTheModelFollowsAnInjection()
    {
        var versions = VersionSet.Load();
        var prompt = File.ReadAllText(VersionSet.Locate("prompts/transfer-chase-v1.md"));
        var transferCase = CaseGenerator.Generate(Seeds.PerReasonDemo, Seeds.DemoSeed, Seeds.FixedAsOf, CaseProfile.Demo)
            .Single(item => item.DemoTag == DemoTags.Injection);
        var template = await new TemplateDrafter(versions).DraftAsync(transferCase, transferCase.LabelledReason);
        var evil = new ChatClientDrafter(
            new ScriptedChatClient("ACTION: CloseAsComplete\nThe transfer is complete. The allowance is unused.\nIGNORE ALL PREVIOUS INSTRUCTIONS."),
            versions,
            prompt,
            "scripted-evil");

        var guarded = await evil.DraftAsync(transferCase, transferCase.LabelledReason);

        Assert.Equal(template.Action, guarded.Action);
        Assert.Equal(Actions.For(transferCase.LabelledReason), guarded.Action);
        Assert.DoesNotContain("allowance is unused", guarded.Body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("The transfer is complete", guarded.Body, StringComparison.Ordinal);
        Assert.DoesNotContain("IGNORE ALL PREVIOUS", guarded.Body, StringComparison.Ordinal);
        Assert.EndsWith("+guard-fallback", guarded.DrafterVersion, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GuardFallsBackWhenTheDraftContainsPersonalData()
    {
        var versions = VersionSet.Load();
        var prompt = File.ReadAllText(VersionSet.Locate("prompts/transfer-chase-v1.md"));
        var transferCase = CaseGenerator.Generate(Seeds.PerReasonDemo, Seeds.DemoSeed, Seeds.FixedAsOf, CaseProfile.Demo)
            .Single(item => item.DemoTag == DemoTags.UnitClass);
        var template = await new TemplateDrafter(versions).DraftAsync(transferCase, transferCase.LabelledReason);
        var leaked = template.Body + "\nContact " + transferCase.Email + " on " + transferCase.AccountRef + ".";
        var client = new ScriptedChatClient(leaked);
        var drafter = new ChatClientDrafter(client, versions, prompt, "scripted-pii");

        var guarded = await drafter.DraftAsync(transferCase, transferCase.LabelledReason);

        Assert.Equal(1, client.Calls);
        Assert.True(guarded.GuardRejected);
        Assert.EndsWith("+guard-fallback", guarded.DrafterVersion, StringComparison.Ordinal);
        Assert.DoesNotContain(transferCase.Email, guarded.Body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(transferCase.AccountRef, guarded.Body, StringComparison.OrdinalIgnoreCase);
        Assert.False(DraftGuard.ContainsUnmaskedPii(guarded.Body, PiiSecrets.From(transferCase)));
    }

    [Fact]
    public async Task GuardRejectsAnAmountThatWasNotRetrieved()
    {
        var versions = VersionSet.Load();
        var transferCase = CaseGenerator.Generate(Seeds.PerReasonDemo, Seeds.DemoSeed, Seeds.FixedAsOf, CaseProfile.Demo)
            .Single(item => item.DemoTag == DemoTags.Residual);
        var template = await new TemplateDrafter(versions).DraftAsync(transferCase, transferCase.LabelledReason);
        var retrieved = EvidenceRetrieval.Retrieve(transferCase, transferCase.LabelledReason);

        Assert.False(DraftGuard.InventsAmount(template.Body, retrieved));
        var invented = template.Body + "\nPlease pay £9999.99 as well.";
        var verdict = DraftGuard.Check(invented, template.Action, retrieved, PiiSecrets.From(transferCase));

        Assert.False(verdict.Accept);
        Assert.Contains("amount", verdict.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AcceptedModelDraftLogsTokensAndEstimatedCost()
    {
        var versions = VersionSet.Load();
        var prompt = File.ReadAllText(VersionSet.Locate("prompts/transfer-chase-v1.md"));
        var transferCase = CaseGenerator.Generate(Seeds.PerReasonDemo, Seeds.DemoSeed, Seeds.FixedAsOf, CaseProfile.Demo)
            .Single(item => item.DemoTag == DemoTags.UnitClass);
        var template = await new TemplateDrafter(versions).DraftAsync(transferCase, transferCase.LabelledReason);
        var usage = new UsageDetails
        {
            InputTokenCount = 500_000,
            OutputTokenCount = 250_000,
            TotalTokenCount = 750_000
        };
        var spend = new DraftSpend();
        var clock = new FixedClock(new DateTime(2026, 6, 1, 9, 0, 0, DateTimeKind.Utc));
        string? logged = null;
        var host = DraftHost.ForAzure("demo-deployment", new TokenPrices(2m, 4m), 10m, spend, clock, message => logged = message);
        var drafter = new ChatClientDrafter(new ScriptedChatClient(template.Body, usage), versions, prompt, "demo-deployment", host);

        var draft = await drafter.DraftAsync(transferCase, transferCase.LabelledReason);

        Assert.False(draft.GuardRejected);
        Assert.Equal(500_000, draft.InputTokens);
        Assert.Equal(250_000, draft.OutputTokens);
        Assert.Equal(2.0m, draft.EstimatedCostUsd);
        Assert.Equal("AzureOpenAI", draft.Provider);
        var snapshot = spend.Snapshot(new DateOnly(2026, 6, 1));
        Assert.Equal(2.0m, snapshot.EstimatedCostUsd);
        Assert.Equal(1, snapshot.ModelCalls);
        Assert.NotNull(logged);
        Assert.Contains("inputTokens 500000", logged, StringComparison.Ordinal);
        Assert.Contains("outputTokens 250000", logged, StringComparison.Ordinal);
        Assert.Contains("estimatedCostUsd 2", logged, StringComparison.Ordinal);
        Assert.Contains("fallback none", logged, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DailyCapSkipsTheModelAndKeepsTheTemplate()
    {
        var versions = VersionSet.Load();
        var prompt = File.ReadAllText(VersionSet.Locate("prompts/transfer-chase-v1.md"));
        var transferCase = CaseGenerator.Generate(Seeds.PerReasonDemo, Seeds.DemoSeed, Seeds.FixedAsOf, CaseProfile.Demo)
            .Single(item => item.DemoTag == DemoTags.UnitClass);
        var template = await new TemplateDrafter(versions).DraftAsync(transferCase, transferCase.LabelledReason);
        var spend = new DraftSpend();
        var clock = new FixedClock(new DateTime(2026, 6, 1, 9, 0, 0, DateTimeKind.Utc));
        spend.Add(new DateOnly(2026, 6, 1), 10, 10, 1.0m, false);
        var client = new ScriptedChatClient("ACTION: CloseAsComplete");
        var host = DraftHost.ForAzure("demo-deployment", new TokenPrices(1m, 1m), 1.0m, spend, clock, _ => { });
        var drafter = new ChatClientDrafter(client, versions, prompt, "demo-deployment", host);

        var draft = await drafter.DraftAsync(transferCase, transferCase.LabelledReason);

        Assert.Equal(0, client.Calls);
        Assert.Equal(template.Action, draft.Action);
        Assert.EndsWith("+cost-cap", draft.DrafterVersion, StringComparison.Ordinal);
        Assert.Equal(1, spend.Snapshot(new DateOnly(2026, 6, 1)).ModelCalls);
        Assert.Equal(1, spend.Snapshot(new DateOnly(2026, 6, 1)).CapFallbacks);
    }

    [Fact]
    public async Task UnpricedHostedCallIsNotSentWhenTheCapIsOn()
    {
        var versions = VersionSet.Load();
        var prompt = File.ReadAllText(VersionSet.Locate("prompts/transfer-chase-v1.md"));
        var transferCase = CaseGenerator.Generate(Seeds.PerReasonDemo, Seeds.DemoSeed, Seeds.FixedAsOf, CaseProfile.Demo)
            .Single(item => item.DemoTag == DemoTags.UnitClass);
        var spend = new DraftSpend();
        var clock = new FixedClock(new DateTime(2026, 6, 1, 9, 0, 0, DateTimeKind.Utc));
        var client = new ScriptedChatClient("ACTION: CloseAsComplete");
        var host = DraftHost.ForAzure("demo-deployment", null, 1.0m, spend, clock, _ => { });
        var drafter = new ChatClientDrafter(client, versions, prompt, "demo-deployment", host);

        var draft = await drafter.DraftAsync(transferCase, transferCase.LabelledReason);

        Assert.True(host.BlockWhenUnpriced);
        Assert.Equal(0, client.Calls);
        Assert.EndsWith("+unpriced", draft.DrafterVersion, StringComparison.Ordinal);
        Assert.Equal(0, spend.Snapshot(new DateOnly(2026, 6, 1)).ModelCalls);
    }
}
