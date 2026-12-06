using System.Text.RegularExpressions;
using TransferDesk.Core.Domain;

namespace TransferDesk.Core.Privacy;

public sealed record PiiSecrets(
    string Name,
    string Email,
    string Phone,
    string Address,
    string AccountRef,
    DateOnly DateOfBirth)
{
    public static PiiSecrets From(TransferCase transferCase) => new(
        transferCase.ClientName,
        transferCase.Email,
        transferCase.Phone,
        transferCase.PostalAddress,
        transferCase.AccountRef,
        transferCase.DateOfBirth);
}

public static partial class PiiMasker
{
    public static string Mask(string? input, PiiSecrets? secrets = null)
    {
        if (string.IsNullOrEmpty(input))
        {
            return input ?? "";
        }

        var text = input;
        if (secrets is not null)
        {
            text = Replace(text, secrets.Email, MaskEmail(secrets.Email));
            text = Replace(text, secrets.Phone, "•••• ••• •••");
            text = Replace(text, secrets.Address, MaskAddress(secrets.Address));
            text = Replace(text, secrets.AccountRef, MaskAccount(secrets.AccountRef));
            text = Replace(text, secrets.Name, MaskName(secrets.Name));
            text = Replace(text, secrets.DateOfBirth.ToString("yyyy-MM-dd"), "••••-••-••");
            text = Replace(text, secrets.DateOfBirth.ToString("dd/MM/yyyy"), "••/••/••••");
        }

        text = EmailPattern().Replace(text, match => MaskEmail(match.Value));
        text = PhonePattern().Replace(text, "•••• ••• •••");
        text = PostcodePattern().Replace(text, "ZX•• •••");
        text = IdentifierPattern().Replace(text, "•• •••••• •");
        text = AccountPattern().Replace(text, match => MaskAccount(match.Value));
        return text;
    }

    public static string MaskName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "•••";
        }

        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return string.Join(' ', parts.Select(part =>
        {
            var first = char.ToUpperInvariant(part[0]);
            return first + new string('•', Math.Max(1, part.Length - 1));
        }));
    }

    public static string MaskEmail(string email)
    {
        var at = email.IndexOf('@');
        if (at <= 0)
        {
            return "•••@•••.•••";
        }

        return char.ToUpperInvariant(email[0]) + "•••@•••.•••";
    }

    public static string MaskAccount(string account)
    {
        if (string.IsNullOrEmpty(account))
        {
            return "••";
        }

        if (account.Length <= 2)
        {
            return "••";
        }

        return "••••" + account[^2..];
    }

    public static string MaskAddress(string address) =>
        string.IsNullOrWhiteSpace(address) ? "•• ••••" : "•• •••• ••••, ••••••••, ZX•• •••";

    public static TransferCase MaskCase(TransferCase transferCase)
    {
        var secrets = PiiSecrets.From(transferCase);
        return transferCase with
        {
            ClientName = MaskName(transferCase.ClientName),
            Email = MaskEmail(transferCase.Email),
            Phone = "•••• ••• •••",
            PostalAddress = MaskAddress(transferCase.PostalAddress),
            AccountRef = MaskAccount(transferCase.AccountRef),
            DateOfBirth = new DateOnly(1900, 1, 1),
            Events = transferCase.Events.Select(ev => ev with
            {
                Summary = Mask(ev.Summary, secrets),
                Body = Mask(ev.Body, secrets)
            }).ToList()
        };
    }

    private static string Replace(string text, string? raw, string masked)
    {
        if (string.IsNullOrWhiteSpace(raw) || raw.Length < 3)
        {
            return text;
        }

        return text.Replace(raw, masked, StringComparison.OrdinalIgnoreCase);
    }

    [GeneratedRegex(@"\b[A-Z0-9._%+\-]+@[A-Z0-9.\-]+\.[A-Z]{2,}\b", RegexOptions.IgnoreCase)]
    private static partial Regex EmailPattern();

    [GeneratedRegex(@"\b0\d{3,4}\s?\d{3}\s?\d{3,4}\b")]
    private static partial Regex PhonePattern();

    [GeneratedRegex(@"\b[A-Z]{1,2}\d{1,2}\s?\d[A-Z]{2}\b", RegexOptions.IgnoreCase)]
    private static partial Regex PostcodePattern();

    [GeneratedRegex(@"\b[A-Z]{2}\d{6}[A-Z]\b", RegexOptions.IgnoreCase)]
    private static partial Regex IdentifierPattern();

    [GeneratedRegex(@"\bSYN-\d{4,}\b", RegexOptions.IgnoreCase)]
    private static partial Regex AccountPattern();
}
