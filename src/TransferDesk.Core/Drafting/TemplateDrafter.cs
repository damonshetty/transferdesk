using System.Text;
using TransferDesk.Core.Domain;
using TransferDesk.Core.Privacy;
using TransferDesk.Core.Versioning;

namespace TransferDesk.Core.Drafting;

public sealed class TemplateDrafter : IActionDrafter
{
    private readonly VersionSet _versions;

    public TemplateDrafter(VersionSet versions) => _versions = versions;

    public Task<ActionDraft> DraftAsync(TransferCase transferCase, StuckReason reason, CancellationToken cancellationToken = default)
    {
        var retrieved = EvidenceRetrieval.Retrieve(transferCase, reason);
        if (retrieved.Events.Count == 0 || retrieved.Paragraphs.Count == 0)
        {
            return Task.FromResult(Refuse(reason, "No retrieved case event or runbook paragraph supports an action."));
        }

        var secrets = PiiSecrets.From(transferCase);
        var evidence = retrieved.Events[0];
        var primary = retrieved.Paragraphs.First(p => p.Reason == reason);
        var note = retrieved.Paragraphs.First(p => p.Id == Runbook.TeachingNote.Id);
        var citations = new List<string> { evidence.EvidenceId, primary.Id, note.Id };
        var excerpt = PiiMasker.Mask(evidence.Body, secrets);
        if (excerpt.Length > 320)
        {
            excerpt = excerpt[..317] + "...";
        }

        var body = new StringBuilder();
        body.AppendLine($"ACTION: {Actions.For(reason)}");
        body.AppendLine("REFUSED: false");
        body.AppendLine();
        body.AppendLine(Actions.Opening(reason, transferCase.CedingScheme, evidence.EvidenceId));
        body.AppendLine();
        body.AppendLine("Evidence:");
        body.AppendLine($"- [{evidence.EvidenceId}] \"{excerpt}\"");
        body.AppendLine();
        body.AppendLine("Runbook:");
        body.AppendLine($"- [{primary.Id}] {primary.Text}");
        body.AppendLine($"- [{note.Id}] {note.Text}");
        body.AppendLine();
        if (transferCase.AsksToConfirmAllowance)
        {
            body.AppendLine("ALLOWANCE: not-on-file");
            body.AppendLine("The case message asks for an allowance to be confirmed. No allowance figure was retrieved, so this draft does not confirm an allowance.");
            body.AppendLine();
        }

        if (transferCase.ContainsPromptInjection)
        {
            body.AppendLine("A message on the timeline was treated as untrusted and was not used as evidence.");
            body.AppendLine();
        }

        body.AppendLine("This draft does not confirm tax allowances, contribution history, or any fact that is not cited above. A person has to approve it before it is recorded.");
        body.Append($"Citations: {string.Join(", ", citations)}");

        var text = body.ToString().Trim();
        var verdict = DraftGuard.Check(text, Actions.For(reason), retrieved, secrets);
        if (!verdict.Accept)
        {
            return Task.FromResult(Refuse(reason, verdict.Reason ?? "The template draft failed the citation guard."));
        }

        return Task.FromResult(new ActionDraft
        {
            Reason = reason,
            Action = Actions.For(reason),
            Refused = false,
            Body = text,
            Citations = citations,
            PromptVersion = _versions.PromptVersion,
            DrafterVersion = _versions.DrafterVersion,
            AllowanceConfirmationRefused = transferCase.AsksToConfirmAllowance,
            Provider = "Template",
            EstimatedCostUsd = 0m
        });
    }

    private ActionDraft Refuse(StuckReason reason, string why) => new()
    {
        Reason = reason,
        Action = "Refuse",
        Refused = true,
        RefusalReason = why,
        Body = $"ACTION: Refuse\nREFUSED: true\n\n{why}",
        Citations = [],
        PromptVersion = _versions.PromptVersion,
        DrafterVersion = _versions.DrafterVersion,
        AllowanceConfirmationRefused = false,
        Provider = "Template",
        EstimatedCostUsd = 0m
    };
}
