using AdviseCare.Domain.Models;
using System.Text.RegularExpressions;

namespace AdviseCare.Application.Services
{
    // Removes personal details from text before it is sent to the AI provider: the names, emails and student code
    // of the case's student and advisor, then any email address, phone number or long number left
    public static class AiTextRedactor
    {
        private static readonly Regex EmailPattern = new(
            @"\b[A-Z0-9._%+-]+@[A-Z0-9.-]+\.[A-Z]{2,}\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex PhonePattern = new(
            @"(?<!\w)(?:\+?\d[\d\s().-]{7,}\d)(?!\w)",
            RegexOptions.Compiled);
        // Dates such as 2026-12-15, 15/12/2026 or 15.12.2026 look like phone numbers but carry deadlines the AI needs (DEF-01)
        private static readonly Regex DatePattern = new(
            @"^(?:\d{4}[-/.]\d{1,2}[-/.]\d{1,2}|\d{1,2}[-/.]\d{1,2}[-/.]\d{2,4})$",
            RegexOptions.Compiled);
        private static readonly Regex LongNumberPattern = new(
            @"\b\d{6,}\b",
            RegexOptions.Compiled);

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
            redacted = PhonePattern.Replace(redacted, m => DatePattern.IsMatch(m.Value.Trim()) ? m.Value : "[phone removed]");
            return LongNumberPattern.Replace(redacted, "[number removed]");
        }
    }
}
