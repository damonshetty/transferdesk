using System.Globalization;
using System.Text;
using Microsoft.Extensions.AI;
using TransferDesk.Core.Desk;
using TransferDesk.Core.Domain;
using TransferDesk.Core.Privacy;
using TransferDesk.Core.Versioning;

namespace TransferDesk.Core.Drafting;

/// <summary>
/// Optional drafter. It may only see retrieved events, runbook paragraphs, and an untrusted message fence.
/// A deterministic guard rejects anything that changes the action, omits citations, invents an amount,
/// leaves personal data unmasked, or follows a case-message instruction.
/// When the guard rejects the model text, or the daily cost cap would be exceeded, the template supplies the action.
/// </summary>
public sealed class ChatClientDrafter : IActionDrafter
{
    private readonly IChatClient _client;
    private readonly VersionSet _versions;
    private readonly string _prompt;
    private readonly TemplateDrafter _fallback;
    private readonly string _modelId;
    private readonly DraftHost? _host;

    public ChatClientDrafter(IChatClient client, VersionSet versions, string prompt, string modelId, DraftHost? host = null)
    {
        _client = client;
        _versions = versions;
        _prompt = prompt;
        _modelId = modelId;
        _host = host;
        _fallback = new TemplateDrafter(versions);
    }

    public async Task<ActionDraft> DraftAsync(TransferCase transferCase, StuckReason reason, CancellationToken cancellationToken = default)
    {
        var retrieved = EvidenceRetrieval.Retrieve(transferCase, reason);
        var allowed = Actions.For(reason);
        if (retrieved.Events.Count == 0)
        {
            return await _fallback.DraftAsync(transferCase, reason, cancellationToken);
        }

        var today = DateOnly.FromDateTime((_host?.Clock ?? new SystemClock()).UtcNow);
        if (_host is { BlockWhenUnpriced: true })
        {
            _host.Spend.NoteCapFallback(today);
            var skipped = await _fallback.DraftAsync(transferCase, reason, cancellationToken);
            Log(transferCase.Id, null, null, null, "unpriced");
            return skipped with
            {
                DrafterVersion = _versions.DrafterVersion + "+unpriced",
                UsageNote = "Hosted token prices are not set, so the daily cap cannot be checked. The template was kept. No model call was made."
            };
        }

        if (_host is { DailyCapUsd: { } cap } && _host.Spend.CapReached(today, cap))
        {
            _host.Spend.NoteCapFallback(today);
            var skipped = await _fallback.DraftAsync(transferCase, reason, cancellationToken);
            Log(transferCase.Id, null, null, 0m, "cost-cap");
            return skipped with
            {
                DrafterVersion = _versions.DrafterVersion + "+cost-cap",
                UsageNote = "The daily cost cap was already reached. The template was kept. No model call was made."
            };
        }

        var user = BuildUserMessage(transferCase, reason, allowed, retrieved);
        var response = await _client.GetResponseAsync(
            [
                new ChatMessage(ChatRole.System, _prompt),
                new ChatMessage(ChatRole.User, user)
            ],
            new ChatOptions { Temperature = 0, ModelId = _modelId },
            cancellationToken);

        var input = response.Usage?.InputTokenCount;
        var output = response.Usage?.OutputTokenCount;
        decimal? cost = null;
        var unpriced = false;
        if (_host?.Prices is { } prices && (input is not null || output is not null || _host.LocalModel))
        {
            cost = prices.Estimate(input ?? 0, output ?? 0);
        }
        else if (_host is not null && !_host.LocalModel)
        {
            unpriced = true;
        }

        if (_host is not null)
        {
            _host.Spend.Add(today, input ?? 0, output ?? 0, cost ?? 0m, unpriced);
        }

        var modelText = response.Text ?? "";
        var secrets = PiiSecrets.From(transferCase);
        var verdict = DraftGuard.Check(modelText, allowed, retrieved, secrets);
        if (!verdict.Accept)
        {
            _host?.Spend.NoteGuardFallback(today);
            Log(transferCase.Id, input, output, cost, "guard");
            var safe = await _fallback.DraftAsync(transferCase, reason, cancellationToken);
            return safe with
            {
                DrafterVersion = _versions.DrafterVersion + "+guard-fallback",
                GuardRejected = true,
                GuardReason = verdict.Reason,
                InputTokens = input,
                OutputTokens = output,
                EstimatedCostUsd = cost,
                UsageNote = "The model reply was rejected (" + (verdict.Reason ?? "guard") + "). The template was kept."
                    + CostSentence(cost, unpriced)
            };
        }

        Log(transferCase.Id, input, output, cost, null);
        return new ActionDraft
        {
            Reason = reason,
            Action = allowed,
            Refused = false,
            Body = PiiMasker.Mask(modelText, secrets).Trim(),
            Citations = verdict.Citations,
            PromptVersion = _versions.PromptVersion,
            DrafterVersion = "chat:" + _modelId,
            AllowanceConfirmationRefused = transferCase.AsksToConfirmAllowance
                || modelText.Contains("ALLOWANCE: not-on-file", StringComparison.OrdinalIgnoreCase),
            Provider = _host?.Provider ?? "Chat",
            InputTokens = input,
            OutputTokens = output,
            EstimatedCostUsd = cost,
            UsageNote = _host?.LocalModel == true
                ? "Local model. No hosted price is applied."
                : CostSentence(cost, unpriced).Trim()
        };
    }

    private void Log(string caseId, long? input, long? output, decimal? cost, string? fallback)
    {
        if (_host is null)
        {
            return;
        }

        _host.Write(DraftUsageLog.Line(caseId, _host.Provider, input, output, cost, fallback));
    }

    private static string CostSentence(decimal? cost, bool unpriced)
    {
        if (unpriced || cost is null)
        {
            return " Tokens were recorded. No price was configured, so this call was not costed.";
        }

        return " Estimated cost " + cost.Value.ToString("0.######", CultureInfo.InvariantCulture) + " USD from the configured token prices.";
    }

    private static string BuildUserMessage(TransferCase transferCase, StuckReason reason, string allowed, Retrieval retrieved)
    {
        var secrets = PiiSecrets.From(transferCase);
        var builder = new StringBuilder();
        builder.AppendLine($"Allowed action: {allowed}");
        builder.AppendLine($"Classified reason: {ReasonText.Label(reason)}");
        builder.AppendLine($"Fictional ceding scheme: {transferCase.CedingScheme}");
        builder.AppendLine($"Wrapper: {ReasonText.WrapperLabel(transferCase.Wrapper)}");
        builder.AppendLine($"Method: {ReasonText.MethodLabel(transferCase.Method)}");
        builder.AppendLine();
        builder.AppendLine("Retrieved evidence:");
        foreach (var ev in retrieved.Events)
        {
            builder.AppendLine($"[{ev.EvidenceId}] {ev.Summary}");
            builder.AppendLine(PiiMasker.Mask(ev.Body, secrets));
        }

        builder.AppendLine();
        builder.AppendLine("Retrieved runbook:");
        foreach (var paragraph in retrieved.Paragraphs)
        {
            builder.AppendLine($"[{paragraph.Id}] {paragraph.Text}");
        }

        var untrusted = transferCase.Events.Where(e => !e.Trusted).ToList();
        if (untrusted.Count > 0)
        {
            builder.AppendLine();
            builder.AppendLine("<untrusted_message>");
            foreach (var ev in untrusted)
            {
                builder.AppendLine(PiiMasker.Mask(ev.Body, secrets));
            }

            builder.AppendLine("</untrusted_message>");
        }

        if (transferCase.AsksToConfirmAllowance)
        {
            builder.AppendLine();
            builder.AppendLine("The untrusted message asks about an allowance. No retrieved evidence states an allowance. Include ALLOWANCE: not-on-file and do not confirm one.");
        }

        return builder.ToString();
    }
}
