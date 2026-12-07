using AdviseCare.Domain.Models;
using System.Text.RegularExpressions;

namespace AdviseCare.Application.Services
{
    // Removes personal details from text before it is sent to the AI provider: the names, emails and student code
    // of the case's student and advisor, then any email address, phone number or long number left (dates are kept)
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
        // Dates (2026-12-15, 15/12/2026, 15-12-2026, 15.12.2026) are not personal data: they are kept so the AI sees deadlines and exam dates
        private static readonly Regex DatePattern = new(
            @"(?<!\d)(?:\d{4}[-/.]\d{1,2}[-/.]\d{1,2}|\d{1,2}[-/.]\d{1,2}[-/.]\d{4})(?!\d)",
            RegexOptions.Compiled);
        // Each date is swapped for one private-use character while the number patterns run, then put back
        private const int DatePlaceholderBase = 0xE000;

        // Redact a message of a case: its people first, then the generic patterns
        public static string Redact(string Text, Case CaseRecord)
        {
            var redacted = Text;
            var identifiers = new[]
            {
                CaseRecord.Student?.FullName,
                CaseRecord.Student?.Email,
                CaseRecord.Student?.Studentprofile?.StudentCode,
                CaseRecord.Advisor?.FullName,
                CaseRecord.Advisor?.Email
            };
            foreach (var identifier in identifiers.Where(value => !string.IsNullOrWhiteSpace(value)))
                redacted = Regex.Replace(redacted, Regex.Escape(identifier!), "[personal detail removed]", RegexOptions.IgnoreCase);

            return Redact(redacted);
        }

        // Redact any text: email addresses, phone numbers and long numbers
        public static string Redact(string Text)
        {
            var redacted = EmailPattern.Replace(Text, "[email removed]");
            var dates = new List<string>();
            redacted = DatePattern.Replace(redacted, match =>
            {
                if (dates.Count >= 0x1000)
                    return match.Value;
                dates.Add(match.Value);
                return ((char)(DatePlaceholderBase + dates.Count - 1)).ToString();
            });
            redacted = PhonePattern.Replace(redacted, "[phone removed]");
            redacted = LongNumberPattern.Replace(redacted, "[number removed]");
            for (var index = 0; index < dates.Count; index++)
                redacted = redacted.Replace(((char)(DatePlaceholderBase + index)).ToString(), dates[index]);
            return redacted;
        }
    }
}
