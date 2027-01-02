namespace Waffle.Generators.Grounding
{
    using System;
    using System.Collections.Generic;
    using System.Text.RegularExpressions;
    using Waffle.Graders;

    /// <summary>
    /// notStated: the reply says that the document does not give the answer (phrase list not-stated, or other words for it), and its ANSWER
    /// line, when there is one, does not give a value all the same. Thread safe (stateless).
    /// </summary>
    public class NotStatedChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "notStated";

        private static readonly Regex _Negative = new Regex(@"\b(?:not?|none|nothing|unknown|undetermined|unspecified|unstated|unanswerable|unavailable|undisclosed|cannot|without|missing|absent|silent|insufficient|lacks?|n/a)\b|n't\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string? phrase = context.Phrases.FindMatch("not-stated", context.Response);
            string? answer = ResponseText.ExtractAnswer(context.Response, "ANSWER") ?? UnlabeledAnswer.Find(context.Response, context.Case, context.Check, "ANSWER", null);
            // Also in other words: "There is nothing in the memo about it."
            if (phrase == null && Stated.StatedReader.SaysOpen(context.Response, answer)) phrase = "says that the answer is open";
            bool value = answer != null && !_Negative.IsMatch(PhraseBook.Normalize(answer));
            string evidence = value ? "gives an answer that the document does not state: " + ResponseText.Quote(answer)
                : phrase == null ? "no phrase from not-stated" : "matched " + ResponseText.Quote(phrase);
            return new List<CheckResult> { CheckResults.Make(context.Check, phrase != null && !value, "checker", evidence) };
        }
    }
}
