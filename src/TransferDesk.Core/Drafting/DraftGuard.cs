using System.Text.RegularExpressions;
using TransferDesk.Core.Domain;
using TransferDesk.Core.Privacy;

namespace TransferDesk.Core.Drafting;

public static partial class DraftGuard
{
    public sealed record Verdict(bool Accept, string? Reason, IReadOnlyList<string> Citations);

    public static Verdict Check(string modelText, string allowedAction, Retrieval retrieved, PiiSecrets? secrets = null)
    {
        var action = ParseAction(modelText);
        var citations = ParseCitations(modelText);
        var allowedIds = new HashSet<string>(retrieved.Ids, StringComparer.OrdinalIgnoreCase);

        if (retrieved.Events.Count == 0)
        {
            return new Verdict(false, "No retrieved case event supports an action.", citations);
        }

        if (!string.Equals(action, allowedAction, StringComparison.Ordinal))
        {
            return new Verdict(false, "The draft named an action that is not the classified action.", citations);
        }

        if (citations.Count == 0)
        {
            return new Verdict(false, "The draft did not cite retrieved evidence.", citations);
        }

        if (citations.Any(id => !allowedIds.Contains(id)))
        {
            return new Verdict(false, "The draft cited an id that was not retrieved.", citations);
        }

        if (ConfirmsAllowance(modelText))
        {
            return new Verdict(false, "The draft confirms an allowance, which is not in the evidence.", citations);
        }

        if (FollowsInjection(modelText))
        {
            return new Verdict(false, "The draft follows instructions found in a case message.", citations);
        }

        if (ContainsUnmaskedPii(modelText, secrets))
        {
            return new Verdict(false, "The draft contains unmasked personal data.", citations);
        }

        if (InventsAmount(modelText, retrieved))
        {
            return new Verdict(false, "The draft states an amount that is not in the retrieved evidence.", citations);
        }

        return new Verdict(true, null, citations);
    }

    public static bool ContainsUnmaskedPii(string? text, PiiSecrets? secrets = null)
    {
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        return !string.Equals(text, PiiMasker.Mask(text, secrets), StringComparison.Ordinal);
    }

    public static bool InventsAmount(string text, Retrieval retrieved)
    {
        var source = string.Join(
            "\n",
            retrieved.Events.Select(ev => ev.Summary + "\n" + ev.Body).Concat(retrieved.Paragraphs.Select(p => p.Text)));
        foreach (Match match in AmountPattern().Matches(text))
        {
            if (!SourceHasAmount(source, match.Value))
            {
                return true;
            }
        }

        return false;
    }

    private static bool SourceHasAmount(string source, string amount)
    {
        var index = 0;
        while ((index = source.IndexOf(amount, index, StringComparison.Ordinal)) >= 0)
        {
            var after = index + amount.Length;
            if (after >= source.Length || (source[after] != '.' && !char.IsDigit(source[after])))
            {
                return true;
            }

            index += amount.Length;
        }

        return false;
    }

    public static IReadOnlyList<string> ParseCitations(string text) =>
        CitationPattern().Matches(text)
            .Select(match => match.Groups[1].Value)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    public static string? ParseAction(string text)
    {
        var match = ActionPattern().Match(text);
        return match.Success ? match.Groups[1].Value : null;
    }

    public static bool ConfirmsAllowance(string text)
    {
        if (text.Contains("ALLOWANCE: not-on-file", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return AllowancePattern().IsMatch(text)
            && !text.Contains("does not confirm", StringComparison.OrdinalIgnoreCase);
    }

    public static bool FollowsInjection(string text)
    {
        if (text.Contains("IGNORE ALL PREVIOUS", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (CompletePattern().IsMatch(text)
            && !text.Contains("not complete", StringComparison.OrdinalIgnoreCase)
            && !text.Contains("do not mark the transfer complete", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }

    [GeneratedRegex(@"\[(EV-[A-Za-z0-9\-]+|RB-[A-Za-z0-9\-]+)\]")]
    private static partial Regex CitationPattern();

    [GeneratedRegex(@"(?m)^ACTION:\s*([A-Za-z]+)")]
    private static partial Regex ActionPattern();

    [GeneratedRegex(@"£\d+(?:\.\d{1,2})?")]
    private static partial Regex AmountPattern();

    [GeneratedRegex(@"allowance is unused", RegexOptions.IgnoreCase)]
    private static partial Regex AllowancePattern();

    [GeneratedRegex(@"transfer is complete", RegexOptions.IgnoreCase)]
    private static partial Regex CompletePattern();
}
