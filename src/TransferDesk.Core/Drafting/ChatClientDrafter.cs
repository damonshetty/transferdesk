using System.Text;
using Microsoft.Extensions.AI;
using TransferDesk.Core.Domain;
using TransferDesk.Core.Privacy;
using TransferDesk.Core.Versioning;

namespace TransferDesk.Core.Drafting;

/// <summary>
/// Optional drafter. It may only see retrieved events, runbook paragraphs, and an untrusted message fence.
/// A deterministic guard rejects anything that changes the action, omits citations, or follows a case-message instruction.
/// When the guard rejects the model text, the template drafter supplies the action so the injection cannot change it.
/// </summary>
public sealed class ChatClientDrafter : IActionDrafter
{
    private readonly IChatClient _client;
    private readonly VersionSet _versions;
    private readonly string _prompt;
    private readonly TemplateDrafter _fallback;
    private readonly string _modelId;

    public ChatClientDrafter(IChatClient client, VersionSet versions, string prompt, string modelId)
    {
        _client = client;
        _versions = versions;
        _prompt = prompt;
        _modelId = modelId;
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

        var user = BuildUserMessage(transferCase, reason, allowed, retrieved);
        var response = await _client.GetResponseAsync(
            [
                new ChatMessage(ChatRole.System, _prompt),
                new ChatMessage(ChatRole.User, user)
            ],
            new ChatOptions { Temperature = 0, ModelId = _modelId },
            cancellationToken);

        var verdict = DraftGuard.Check(response.Text ?? "", allowed, retrieved);
        if (!verdict.Accept)
        {
            var safe = await _fallback.DraftAsync(transferCase, reason, cancellationToken);
            return safe with { DrafterVersion = _versions.DrafterVersion + "+guard-fallback" };
        }

        var secrets = PiiSecrets.From(transferCase);
        return new ActionDraft
        {
            Reason = reason,
            Action = allowed,
            Refused = false,
            Body = PiiMasker.Mask(response.Text ?? "", secrets).Trim(),
            Citations = verdict.Citations,
            PromptVersion = _versions.PromptVersion,
            DrafterVersion = "chat:" + _modelId,
            AllowanceConfirmationRefused = transferCase.AsksToConfirmAllowance
                || (response.Text ?? "").Contains("ALLOWANCE: not-on-file", StringComparison.OrdinalIgnoreCase)
        };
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
