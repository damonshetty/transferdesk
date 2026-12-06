using TransferDesk.Core.Domain;

namespace TransferDesk.Core.Drafting;

public sealed record Retrieval(IReadOnlyList<CaseEvent> Events, IReadOnlyList<RunbookParagraph> Paragraphs)
{
    public IReadOnlyCollection<string> Ids =>
        Events.Select(e => e.EvidenceId).Concat(Paragraphs.Select(p => p.Id)).ToArray();
}

public static class EvidenceRetrieval
{
    public static Retrieval Retrieve(TransferCase transferCase, StuckReason reason) =>
        new(
            transferCase.Events.Where(e => e.Trusted && e.Supports == reason).ToList(),
            Runbook.For(reason));
}
