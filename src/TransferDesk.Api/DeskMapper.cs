using System.Globalization;
using TransferDesk.Core.Desk;
using TransferDesk.Core.Domain;
using TransferDesk.Core.Drafting;
using TransferDesk.Core.Governance;

namespace TransferDesk.Api;

public static class DeskMapper
{
    private static readonly CultureInfo Gb = CultureInfo.GetCultureInfo("en-GB");

    public static object Queue(IEnumerable<StoredCase> cases, DateTime now)
    {
        var items = cases.Select(item => Summary(item, now)).OrderBy(item => item.DaysToSla).ThenBy(item => item.Id).ToList();
        return new
        {
            cases = items,
            counts = new
            {
                total = items.Count,
                open = items.Count(item => item.Status == "Open"),
                overdue = items.Count(item => item.SlaBand == "overdue"),
                dueSoon = items.Count(item => item.SlaBand == "due"),
                refused = items.Count(item => item.DraftRefused)
            }
        };
    }

    public static object Detail(StoredCase stored, DateTime now)
    {
        var summary = Summary(stored, now);
        var retrieval = EvidenceRetrieval.Retrieve(stored.Case, stored.Classification.ChosenReason);
        return new
        {
            summary.Id,
            summary.Wrapper,
            summary.Method,
            summary.CedingScheme,
            summary.Status,
            summary.ChosenReason,
            summary.ChosenReasonLabel,
            summary.ChosenSource,
            summary.OpenedUtc,
            summary.OpenedLabel,
            summary.SlaDueUtc,
            summary.SlaDueLabel,
            summary.DaysOpen,
            summary.DaysToSla,
            summary.SlaBand,
            summary.SlaText,
            summary.ClientMasked,
            summary.DraftRefused,
            summary.DemoTag,
            accountMasked = stored.Case.AccountRef,
            emailMasked = stored.Case.Email,
            phoneMasked = stored.Case.Phone,
            addressMasked = stored.Case.PostalAddress,
            dobMasked = "••/••/••••",
            seedLabel = stored.Case.LabelledReason.ToString(),
            seedLabelText = ReasonText.Label(stored.Case.LabelledReason),
            containsPromptInjection = stored.Case.ContainsPromptInjection,
            asksToConfirmAllowance = stored.Case.AsksToConfirmAllowance,
            classification = new
            {
                rulesAbstained = stored.Classification.RulesAbstained,
                rulesPrediction = stored.Classification.RulesPrediction?.ToString(),
                rulesPredictionLabel = stored.Classification.RulesPrediction is { } rules
                    ? ReasonText.Label(rules)
                    : null,
                rulesExplanation = stored.Classification.RulesExplanation,
                mlPrediction = stored.Classification.MlPrediction.ToString(),
                mlPredictionLabel = ReasonText.Label(stored.Classification.MlPrediction),
                mlConfidence = stored.Classification.MlConfidence,
                chosenSource = stored.Classification.ChosenSource,
                chosenReason = stored.Classification.ChosenReason.ToString(),
                chosenReasonLabel = ReasonText.Label(stored.Classification.ChosenReason),
                chosenConfidence = stored.Classification.ChosenConfidence,
                modelVersion = stored.Classification.ModelVersion,
                rulesVersion = stored.Classification.RulesVersion
            },
            draft = Draft(stored),
            submittedBody = stored.SubmittedBody,
            reviewer = stored.Reviewer,
            decisionNote = stored.DecisionNote,
            events = stored.Case.Events.Select(ev => new
            {
                evidenceId = ev.EvidenceId,
                occurredUtc = ev.OccurredUtc.ToString("o"),
                occurredLabel = ev.OccurredUtc.ToString("d MMM yyyy HH:mm", Gb) + " UTC",
                kind = ev.Kind,
                actor = ev.Actor,
                summary = ev.Summary,
                body = ev.Body,
                trusted = ev.Trusted,
                supports = ev.Supports?.ToString(),
                supportsLabel = ev.Supports is { } reason ? ReasonText.Label(reason) : null
            }),
            runbook = retrieval.Paragraphs.Select(paragraph => new
            {
                id = paragraph.Id,
                text = paragraph.Text
            })
        };
    }

    public static object Governance(GovernanceEntry entry) => new
    {
        id = entry.Id,
        occurredUtc = entry.OccurredUtc.ToString("o"),
        occurredLabel = entry.OccurredUtc.ToString("d MMM yyyy HH:mm", Gb) + " UTC",
        caseId = entry.CaseId,
        modelVersion = entry.ModelVersion,
        promptVersion = entry.PromptVersion,
        rulesVersion = entry.RulesVersion,
        drafterVersion = entry.DrafterVersion,
        evidenceIds = entry.EvidenceIds.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
        decision = entry.Decision,
        reviewer = entry.Reviewer,
        action = entry.Action,
        actionLabel = ReasonText.ActionLabel(entry.Action),
        draftText = entry.DraftText,
        note = entry.Note
    };

    private static CaseSummary Summary(StoredCase stored, DateTime now)
    {
        var daysOpen = Math.Max(0, WholeDays((now - stored.Case.OpenedUtc).TotalDays));
        var daysToSla = WholeDays((stored.Case.SlaDueUtc - now).TotalDays);
        var band = daysToSla < 0 ? "overdue" : daysToSla <= 5 ? "due" : "ok";
        var slaText = daysToSla < 0
            ? $"{daysOpen}d open · {Math.Abs(daysToSla)}d over the teaching SLA"
            : daysToSla == 0
                ? $"{daysOpen}d open · due today"
                : $"{daysOpen}d open · {daysToSla}d left";

        return new CaseSummary(
            stored.Case.Id,
            ReasonText.WrapperLabel(stored.Case.Wrapper),
            ReasonText.MethodLabel(stored.Case.Method),
            stored.Case.CedingScheme,
            stored.Status,
            stored.Classification.ChosenReason.ToString(),
            ReasonText.Label(stored.Classification.ChosenReason),
            stored.Classification.ChosenSource,
            stored.Case.OpenedUtc.ToString("o"),
            stored.Case.OpenedUtc.ToString("d MMM yyyy", Gb),
            stored.Case.SlaDueUtc.ToString("o"),
            stored.Case.SlaDueUtc.ToString("d MMM yyyy", Gb),
            daysOpen,
            daysToSla,
            band,
            slaText,
            stored.Case.ClientName,
            stored.Draft.Refused,
            stored.Case.DemoTag);
    }

    private static int WholeDays(double days) => (int)Math.Truncate(days);

    private static object Draft(StoredCase stored) => new
    {
        action = stored.Draft.Action,
        actionLabel = ReasonText.ActionLabel(stored.Draft.Action),
        refused = stored.Draft.Refused,
        refusalReason = stored.Draft.RefusalReason,
        body = stored.Draft.Body,
        citations = stored.Draft.Citations,
        promptVersion = stored.Draft.PromptVersion,
        drafterVersion = stored.Draft.DrafterVersion,
        allowanceConfirmationRefused = stored.Draft.AllowanceConfirmationRefused,
        provider = stored.Draft.Provider,
        inputTokens = stored.Draft.InputTokens,
        outputTokens = stored.Draft.OutputTokens,
        estimatedCostUsd = stored.Draft.EstimatedCostUsd,
        usageNote = stored.Draft.UsageNote,
        guardRejected = stored.Draft.GuardRejected,
        guardReason = stored.Draft.GuardReason
    };

    private sealed record CaseSummary(
        string Id,
        string Wrapper,
        string Method,
        string CedingScheme,
        string Status,
        string ChosenReason,
        string ChosenReasonLabel,
        string ChosenSource,
        string OpenedUtc,
        string OpenedLabel,
        string SlaDueUtc,
        string SlaDueLabel,
        int DaysOpen,
        int DaysToSla,
        string SlaBand,
        string SlaText,
        string ClientMasked,
        bool DraftRefused,
        string? DemoTag);
}
