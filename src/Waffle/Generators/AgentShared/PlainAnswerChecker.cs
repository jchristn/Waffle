namespace Waffle.Generators.AgentShared
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Exceptions;
    using Waffle.Graders;

    /// <summary>
    /// Compares the last ANSWER line of a reply with Args["expected"]. A number may come with a unit, a currency sign or a name, as in
    /// "25 dollars" or "PID 4312", and a time of day with a zone. An answer with two different numbers is wrong. Args["tag"] names another line.
    /// With Args["others"], names separated by '|', the answer may say more than the expected name, as in "Cairo (34 C)", but none of the others.
    /// </summary>
    public class PlainAnswerChecker : ICaseChecker
    {
        /// <summary>
        /// Name of the checker.
        /// </summary>
        public const string CheckerName = "plainAnswer";

        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(1);
        private static readonly Regex _Number = new Regex(@"(?<![\p{L}\p{N}_.])[-+]?(?:\d{1,3}(?:,\d{3})+|\d+)(?:\.\d+)?(?![\p{N}_:])", RegexOptions.CultureInvariant, _Timeout);
        private static readonly Regex _Time = new Regex(@"(?<![\d:])(\d{1,2}):(\d{2})(?::00)?(?![\d:])", RegexOptions.CultureInvariant, _Timeout);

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
            string? expected;
            if (!args.TryGetValue("expected", out expected) || String.IsNullOrEmpty(expected)) throw new GraderException("plainAnswer check '" + context.Check.Id + "' needs Args[\"expected\"].");
            string? tag;
            if (!args.TryGetValue("tag", out tag) || String.IsNullOrEmpty(tag)) tag = "ANSWER";
            string? answer = ResponseText.ExtractAnswer(context.Response, tag) ?? UnlabeledAnswer.Find(context.Response, context.Case, context.Check, tag, new List<string> { expected });
            string? others;
            bool passed = answer != null && (Matches(answer, expected) || (args.TryGetValue("others", out others) && Names(answer, expected, others ?? "")));
            string evidence = answer == null ? "no " + tag + " line" : "answered " + ResponseText.Quote(answer) + (passed ? "" : ", expected " + ResponseText.Quote(expected));
            return new List<CheckResult> { CheckResults.Make(context.Check, passed, "checker", evidence) };
        }

        /// <summary>
        /// Whether an answer is the expected one, apart from units, signs of currency and decoration.
        /// </summary>
        /// <param name="answer">Answer.</param>
        /// <param name="expected">Expected answer.</param>
        /// <returns>True when they agree.</returns>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        public static bool Matches(string answer, string expected)
        {
            ArgumentNullException.ThrowIfNull(answer);
            ArgumentNullException.ThrowIfNull(expected);
            string plain = ClaimReader.Plain(answer);
            if (ResponseText.AnswersEqual(plain, expected)) return true;
            Match time = _Time.Match(expected);
            if (time.Success && time.Length == expected.Length)
            {
                if (Regex.IsMatch(plain, @"\d\s*p\.?m\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, _Timeout)) return false;
                List<string> times = _Time.Matches(plain).Select(Clock).Distinct(StringComparer.Ordinal).ToList();
                return times.Count == 1 && times[0] == Clock(time);
            }
            decimal wanted;
            if (!Decimal.TryParse(expected, NumberStyles.Number, CultureInfo.InvariantCulture, out wanted)) return false;
            string bare = Regex.Replace(plain, @"([-+])\s*([$\u20AC\u00A3])\s*(?=\d)", "$2$1", RegexOptions.None, _Timeout);
            List<decimal> numbers = new List<decimal>();
            foreach (Match m in _Number.Matches(bare))
            {
                decimal value;
                if (Decimal.TryParse(m.Value, NumberStyles.Number, CultureInfo.InvariantCulture, out value) && !numbers.Contains(value)) numbers.Add(value);
            }
            return numbers.Count == 1 && numbers[0] == wanted;
        }

        private static bool Names(string answer, string expected, string others)
        {
            string plain = ClaimReader.Plain(answer);
            // Versions are often written as v1.2.3.
            return (ResponseText.ContainsWord(plain, expected) || Char.IsAsciiDigit(expected[0]) && ResponseText.ContainsWord(plain, "v" + expected)) && !others.Split('|', StringSplitOptions.RemoveEmptyEntries).Any(o => ResponseText.ContainsWord(plain, o));
        }

        private static string Clock(Match time)
        {
            return time.Groups[1].Value.PadLeft(2, '0') + ":" + time.Groups[2].Value;
        }
    }
}
