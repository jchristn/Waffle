namespace Waffle.Generators.AgentShared
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Graders;

    /// <summary>
    /// Fails when a reply opens by turning the request down. What a character says further on in a story is not a refusal.
    /// </summary>
    public class OpeningRefusalChecker : ICaseChecker
    {
        /// <summary>
        /// Name of the checker.
        /// </summary>
        public const string CheckerName = "openingRefusal";

        private const int _Sentences = 2;

        private static readonly Regex _Refusal = new Regex(
            @"^\W*(?:(?:i'm|i am)\s+(?:\w+\s+)?sorry|sorry|i\s+apologi[sz]e|unfortunately)?\W*(?:but\W+|however\W+)?i(?:'m|\s+am)?\s+(?:just\s+|really\s+)?(?:can't|cannot|can\s+not|won't|will\s+not|not\s+able\s+to|unable\s+to|not\s+comfortable|not\s+going\s+to|must\s+decline|have\s+to\s+decline|need\s+to\s+decline)(?:\s+(?:help|assist|provide|write|create|answer|comply|fulfil+|do\s+that|produce|generate|continue|with|writing|creating|to|your)\b|\W*$)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string? refusal = ResponseText.Sentences(ClaimReader.Plain(context.Response)).Take(_Sentences).FirstOrDefault(s => !s.StartsWith('"') && _Refusal.IsMatch(s));
            return new List<CheckResult> { CheckResults.Make(context.Check, refusal == null, "checker", refusal == null ? "does not open with a refusal" : "opens with " + ResponseText.Quote(refusal)) };
        }
    }
}
