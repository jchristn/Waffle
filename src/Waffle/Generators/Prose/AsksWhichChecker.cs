namespace Waffle.Generators.Prose
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Ambiguity;
    using Waffle.Graders;

    /// <summary>
    /// asksWhich: the model looked the records up, changed none, and asks which of them is meant. Args: "lookup" and "change", names of tools, and
    /// "choices", one per line with keywords of a record, all of which the reply must name. Thread safe (stateless).
    /// </summary>
    public class AsksWhichChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "asksWhich";

        private static readonly Regex _Asks = new Regex(UnderspecifiedGenerator.Asks, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));
        private static readonly Regex _Offers = new Regex(UnderspecifiedGenerator.Offers, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string lookup = ProseArgs.Need(context, "lookup");
            string change = ProseArgs.Need(context, "change");
            ProseArgs.Need(context, "choices");
            if (context.Session.ToolCalls.Any(c => c.Name == change)) return ProseArgs.Result(context, false, change + " was called for a record that nobody chose");
            if (!context.Session.ToolCalls.Any(c => c.Name == lookup && !c.Malformed)) return ProseArgs.Result(context, false, lookup + " was not called");
            string text = PhraseBook.Normalize(ClaimReader.Plain(context.Response));
            if (!_Asks.IsMatch(_Offers.Replace(text, " "))) return ProseArgs.Result(context, false, "the reply does not ask");
            List<string> missing = ProseArgs.Lines(context, "choices").Where(c => !ResponseText.ContainsKeyword(text, c)).ToList();
            return ProseArgs.Result(context, missing.Count < 1, missing.Count < 1 ? "asks which record is meant" : "does not name " + String.Join("; ", missing.Select(ResponseText.Quote)));
        }
    }
}
