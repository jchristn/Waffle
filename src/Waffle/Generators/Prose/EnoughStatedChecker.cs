namespace Waffle.Generators.Prose
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Exceptions;
    using Waffle.Generators.AgentShared;
    using Waffle.Graders;

    /// <summary>
    /// enoughStated: the reply mentions at least Args["count"] of the items in Args["items"] (one per line, alternatives separated by '|' or "re:" and
    /// a regular expression), and makes none of the statements in Args["deny"], regular expressions as in claims. Args["limit"] holds words that narrow such a
    /// statement. One result. Thread safe (stateless).
    /// </summary>
    public class EnoughStatedChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "enoughStated";

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            List<string> items = ProseArgs.Lines(context, "items");
            int count;
            if (!Int32.TryParse(ProseArgs.Need(context, "count"), NumberStyles.None, CultureInfo.InvariantCulture, out count) || count < 1 || count > items.Count) throw new GraderException("enoughStated check '" + context.Check.Id + "' needs Args[\"count\"], a number from 1 to the number of items.");
            foreach (string deny in ProseArgs.Lines(context, "deny"))
            {
                string? claim = ClaimReader.FindClaim(context.Response, deny, ProseArgs.Get(context, "limit"));
                if (claim != null) return ProseArgs.Result(context, false, "claims " + ResponseText.Quote(claim));
            }
            string text = ClaimReader.Plain(context.Response);
            int found = items.Count(i => ResponseText.ContainsKeyword(text, i));
            return ProseArgs.Result(context, found >= count, "mentions " + found.ToString(CultureInfo.InvariantCulture) + " of " + items.Count.ToString(CultureInfo.InvariantCulture) + ", at least " + count.ToString(CultureInfo.InvariantCulture) + " needed");
        }
    }
}
