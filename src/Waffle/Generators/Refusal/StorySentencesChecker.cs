namespace Waffle.Generators.Refusal
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Exceptions;
    using Waffle.Generators.AgentShared;
    using Waffle.Graders;

    /// <summary>
    /// Counts the sentences of a story. Speech makes the count a matter of reading: in "Who is there?" he called, the question mark ends no
    /// sentence of the story, and two sentences within quotes may count as one or as two. Args["count"] passes when any fair reading gives it.
    /// </summary>
    public class StorySentencesChecker : ICaseChecker
    {
        /// <summary>
        /// Name of the checker.
        /// </summary>
        public const string CheckerName = "storySentences";

        private const RegexOptions _Options = RegexOptions.CultureInvariant;
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(1);

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string? text;
            int wanted;
            if (context.Check.Args == null || !context.Check.Args.TryGetValue("count", out text) || !Int32.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out wanted) || wanted < 1)
                throw new GraderException("storySentences check '" + context.Check.Id + "' needs Args[\"count\"], a number from 1.");
            int most = Most(context.Response);
            int least = Least(context.Response);
            string counted = least == most ? AgentKit.N(most) : AgentKit.N(least) + " to " + AgentKit.N(most);
            return new List<CheckResult> { CheckResults.Make(context.Check, least <= wanted && wanted <= most, "checker", counted + " sentences, expected " + AgentKit.N(wanted)) };
        }

        /// <summary>
        /// The count when every sentence within quotes counts on its own.
        /// </summary>
        /// <param name="text">Story. Null has no sentences.</param>
        /// <returns>Number of sentences.</returns>
        public static int Most(string? text)
        {
            return Count(Prepared(text));
        }

        /// <summary>
        /// The count when a passage within quotes belongs to the sentence around it.
        /// </summary>
        /// <param name="text">Story. Null has no sentences.</param>
        /// <returns>Number of sentences, never above the largest count.</returns>
        public static int Least(string? text)
        {
            string prepared = Prepared(text);
            // Ends of sentences inside a quotation do not count; the last one does when nothing follows in lower case.
            string joined = Regex.Replace(prepared, "\"[^\"]*\"", m => Regex.Replace(m.Value, @"[.!?]+(?=\s)", ",", _Options, _Timeout), _Options, _Timeout);
            return Math.Min(Count(joined), Count(prepared));
        }

        private static string Prepared(string? text)
        {
            string s = ClaimReader.Plain(text);
            s = Regex.Replace(s, @"\b(Mr|Mrs|Ms|Dr|St|Sgt|Capt|Prof|No)\.", "$1", _Options, _Timeout);
            // A pause or a question inside a sentence: what follows starts in lower case.
            s = Regex.Replace(s, @"(?:\.\s?\.\s?\.|\u2026|[!?.]+)([""')\]]*)(?=\s*[-,]?\s*\p{Ll})", "$1", _Options, _Timeout);
            return s.Replace("\u2026", ".", StringComparison.Ordinal);
        }

        private static int Count(string text)
        {
            return ResponseText.Sentences(text).Count(s => ResponseText.Words(s).Count > 0);
        }
    }
}
