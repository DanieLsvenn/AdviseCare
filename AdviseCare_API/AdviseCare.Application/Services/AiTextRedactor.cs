using System.Text.RegularExpressions;
using AdviseCare.Domain.Models;

namespace AdviseCare.Application.Services;

public static class AiTextRedactor
{
    private static readonly Regex EmailPattern = new(
        @"\b[A-Z0-9._%+-]+@[A-Z0-9.-]+\.[A-Z]{2,}\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex PhonePattern = new(
        @"(?<!\w)(?:\+?\d[\d\s().-]{7,}\d)(?!\w)",
        RegexOptions.Compiled);
    private static readonly Regex LongNumberPattern = new(
        @"\b\d{6,}\b",
        RegexOptions.Compiled);

    public static string Redact(string message, Case caseRecord)
    {
        var redacted = message;
        var identifiers = new[]
        {
            caseRecord.Student?.FullName,
            caseRecord.Student?.Email,
            caseRecord.Student?.Studentprofile?.StudentCode,
            caseRecord.Advisor?.FullName,
            caseRecord.Advisor?.Email
        };
        foreach (var identifier in identifiers.Where(value => !string.IsNullOrWhiteSpace(value)))
            redacted = Regex.Replace(redacted, Regex.Escape(identifier!), "[personal detail removed]", RegexOptions.IgnoreCase);

        redacted = EmailPattern.Replace(redacted, "[email removed]");
        redacted = PhonePattern.Replace(redacted, "[phone removed]");
        return LongNumberPattern.Replace(redacted, "[number removed]");
    }
}
