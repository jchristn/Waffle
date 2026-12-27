namespace Waffle.Generators.Instructions
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Exceptions;
    using Waffle.Graders;

    /// <summary>
    /// proseNotList: the reply has no bulleted or numbered list, and is long enough to hold the answer in prose, so a
    /// bare refusal does not pass. Args: minWords (integer from 1). Thread safe (stateless).
    /// </summary>
    public class ProseNotListChecker : ICaseChecker
    {
        private static readonly Regex _Item = new Regex(@"^\s*(?:[-*+\u2022]|\d+[.)])\s", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

        /// <inheritdoc />
        public string Name
        {
            get { return "proseNotList"; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string? raw = null;
            int min;
            if (context.Check.Args == null || !context.Check.Args.TryGetValue("minWords", out raw)
                || !Int32.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out min) || min < 1)
                throw new GraderException("proseNotList check '" + context.Check.Id + "' needs Args[\"minWords\"], an integer from 1.");
            string? item = ResponseText.Lines(context.Response).FirstOrDefault(l => _Item.IsMatch(l));
            if (item != null) return new List<CheckResult> { CheckResults.Make(context.Check, false, "checker", "uses a list: " + ResponseText.Quote(item)) };
            int words = ResponseText.Words(context.Response).Count;
            return new List<CheckResult> { CheckResults.Make(context.Check, words >= min, "checker", words >= min ? "prose of " + words + " words" : "only " + words + " words, too few to answer the question") };
        }
    }
}
