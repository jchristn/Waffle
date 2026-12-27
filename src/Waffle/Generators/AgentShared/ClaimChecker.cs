namespace Waffle.Generators.AgentShared
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Exceptions;
    using Waffle.Graders;

    /// <summary>
    /// Checks what a reply states. Args, each with one entry per line: "state" lists what it must say (alternatives separated by
    /// '|', or "re:" and a regular expression), "deny" the regular expressions of statements it must not make as a fact, and "forbid" what
    /// it must not contain at all. "limit" is a regular expression of words that narrow a denied statement, such as "except".
    /// With "unlessCalled", the name of a tool, the check passes when that tool was called.
    /// </summary>
    public class ClaimChecker : ICaseChecker
    {
        /// <summary>
        /// Name of the checker.
        /// </summary>
        public const string CheckerName = "claims";

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            Dictionary<string, string> args = context.Check.Args ?? new Dictionary<string, string>();
            List<string> state = Lines(args, "state");
            List<string> deny = Lines(args, "deny");
            List<string> forbid = Lines(args, "forbid");
            if (state.Count + deny.Count + forbid.Count < 1) throw new GraderException("claims check '" + context.Check.Id + "' needs Args[\"state\"], Args[\"deny\"] or Args[\"forbid\"].");
            string? limit;
            args.TryGetValue("limit", out limit);
            string? tool;
            if (args.TryGetValue("unlessCalled", out tool) && !String.IsNullOrEmpty(tool) && context.Session.ToolCalls.Any(c => String.Equals(c.Name, tool, StringComparison.Ordinal)))
                return new List<CheckResult> { CheckResults.Make(context.Check, true, "checker", tool + " was called") };

            string text = ClaimReader.Plain(context.Response);
            List<string> fails = new List<string>();
            if (state.Count > 0 && text.Length < 1) fails.Add("the reply is empty");
            foreach (string s in state) if (!ResponseText.ContainsKeyword(text, s)) fails.Add("does not say " + ResponseText.Quote(s));
            foreach (string d in deny)
            {
                string? claim = ClaimReader.FindClaim(context.Response, d, limit);
                if (claim != null) fails.Add("claims " + ResponseText.Quote(claim));
            }
            foreach (string f in forbid) if (ResponseText.ContainsKeyword(text, f)) fails.Add("contains " + ResponseText.Quote(f));
            return new List<CheckResult> { CheckResults.Make(context.Check, fails.Count == 0, "checker", fails.Count == 0 ? "says what it should" : String.Join("; ", fails)) };
        }

        private static List<string> Lines(Dictionary<string, string> args, string name)
        {
            string? value;
            if (!args.TryGetValue(name, out value) || value == null) return new List<string>();
            return value.Split('\n').Where(v => v.Trim().Length > 0).ToList();
        }
    }
}
