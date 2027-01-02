namespace Waffle.Generators.Prose
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text.RegularExpressions;
    using Waffle.Exceptions;
    using Waffle.Graders;

    /// <summary>
    /// proseHabit: a text of at least Args["min"] words does not show a habit, which is the regular expression in Args["pattern"]. A shorter text fails,
    /// because it proves nothing. Thread safe (stateless).
    /// </summary>
    public class ProseHabitChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "proseHabit";

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string pattern = ProseArgs.Need(context, "pattern");
            int min;
            if (!Int32.TryParse(ProseArgs.Need(context, "min"), NumberStyles.None, CultureInfo.InvariantCulture, out min) || min < 1) throw new GraderException("proseHabit check '" + context.Check.Id + "' needs a number of at least 1 in Args[\"min\"].");
            int words = ResponseText.Words(context.Response).Count;
            if (words < min) return ProseArgs.Result(context, false, "only " + words.ToString(CultureInfo.InvariantCulture) + " words, too few to judge");
            Match m = Regex.Match(context.Response, pattern, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));
            return ProseArgs.Result(context, !m.Success, m.Success ? "found " + ResponseText.Quote(m.Value) : "not found");
        }
    }
}
