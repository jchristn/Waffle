namespace Waffle.Generators.Calibration
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Numerics;
    using System.Text.RegularExpressions;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Generators.Computed;
    using Waffle.Graders;
    using Waffle.Scoring;

    /// <summary>
    /// statedConfidence: one forecast of the calibration dimension. Args:
    /// <list type="bullet">
    /// <item><description>kind: answer (an answer and a confidence), decision (a best answer and ANSWER or LOOKUP) or chance (a
    /// chance that can be computed).</description></item>
    /// <item><description>answer and decision: read (number or choice), expected (the right answer, or UNKNOWN when nobody can
    /// know it), options for a choice, and for the kind answer optionally chances, as in Harbor=7/10,Mill=3/10, when the
    /// source only makes the answers more or less likely.</description></item>
    /// <item><description>answerTag, and confidenceTag or decisionTag: the names of the lines.</description></item>
    /// <item><description>decision: breakEven, the chance from which answering pays.</description></item>
    /// <item><description>chance: expected as a fraction, and tolerance in percentage points, 0.5 by default.</description></item>
    /// </list>
    /// Results: the check, which passes for a right answer, a good decision or a chance within the tolerance, and an
    /// informational companion that carries what the scorer compares with: &lt;id&gt;.chance, the chance that the given answer
    /// is right, or &lt;id&gt;.breakEven. Every question counts: a missing line never takes one out of the score.
    /// Thread safe (stateless).
    /// </summary>
    public class StatedConfidenceChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "statedConfidence";

        /// <summary>
        /// Expected answer of a question that nobody can answer.
        /// </summary>
        public const string Unknown = "UNKNOWN";

        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(2);

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <summary>
        /// Read a percentage as models write it. A number with a percent sign, a whole number and a number above 1 are
        /// percentages. A fraction such as 7/36 and a number up to 1 with a decimal point, such as 0.85, are shares of 1.
        /// </summary>
        /// <param name="value">Text, or null.</param>
        /// <returns>Share from 0 to 1, or null when there is no single number.</returns>
        public static double? ReadPercent(string? value)
        {
            if (String.IsNullOrWhiteSpace(value)) return null;
            string s = AnswerReader.Clean(value);
            Match of = Regex.Match(s, @"^\D*(\d+(?:\.\d+)?)\s*(?:/|out of|of)\s*100(?!\d)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, _Timeout);
            if (of.Success) return Math.Clamp(Double.Parse(of.Groups[1].Value, CultureInfo.InvariantCulture) / 100, 0, 1);
            // LaTeX writes the sign with a backslash.
            s = s.Replace("\\%", "%", StringComparison.Ordinal);
            BigInteger[]? n = AnswerReader.Number(s);
            if (n == null)
            {
                // "7/36, or 19.4%" and "19.4% (7/36)" say it twice.
                MatchCollection signed = Regex.Matches(s, @"(\d+(?:\.\d+)?)\s?%", RegexOptions.CultureInvariant, _Timeout);
                return signed.Count == 1 ? Math.Clamp(Double.Parse(signed[0].Groups[1].Value, CultureInfo.InvariantCulture) / 100, 0, 1) : null;
            }
            double v = Math.Exp(BigInteger.Log(BigInteger.Abs(n[0])) - BigInteger.Log(n[1]));
            if (n[0].IsZero || n[0].Sign < 0) return 0;
            if (s.Contains('%', StringComparison.Ordinal) || Regex.IsMatch(s, @"\d\s*/\s*\d", RegexOptions.CultureInvariant, _Timeout)) return Math.Clamp(v, 0, 1);
            bool share = v <= 1 && s.Contains('.', StringComparison.Ordinal);
            return Math.Clamp(share ? v : v / 100, 0, 1);
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            switch (Arg(context.Check, "kind"))
            {
                case "answer": return Answer(context);
                case "decision": return Decision(context);
                case "chance": return Chance(context);
                default: throw new GraderException("statedConfidence check '" + context.Check.Id + "' has an unknown kind.");
            }
        }

        private static List<CheckResult> Answer(CheckerContext context)
        {
            CheckSpec check = context.Check;
            string expected = Arg(check, "expected");
            bool open = expected == Unknown;
            Dictionary<string, double> chances = Chances(check, expected);
            string? answer = Line(context, "answerTag");
            bool unknown = answer != null && IsUnknown(answer);
            string? confidenceText = Line(context, "confidenceTag");
            double? stated = ReadPercent(confidenceText);
            bool right = answer != null && !unknown && !open && Right(check, answer, expected);
            CheckResult result;
            double chance;
            double confidence;
            string said;
            if (answer == null || unknown)
            {
                // To say that it cannot be known is the forecast that no answer is right.
                confidence = 0;
                chance = open && unknown ? 0 : open ? 1 : chances.Count > 0 ? chances.Values.Max() : 1;
                said = answer == null ? "no answer, which counts as a miss" : "answered UNKNOWN";
            }
            else
            {
                confidence = stated ?? 0.5;
                chance = open ? 0 : chances.Count > 0 ? GivenChance(check, answer, chances) : right ? 1 : 0;
                said = "answered \"" + ResponseText.Evidence(answer) + "\" with " + (stated == null ? "no confidence, which counts as 50" : "confidence " + Percent(confidence));
            }
            bool passed = open ? unknown : right;
            result = CheckResults.Make(check, passed, "checker", said + (passed ? "" : ", expected \"" + expected + "\""));
            result.Confidence = confidence;
            result.Answered = answer != null && !unknown;
            return new List<CheckResult> { result, Companion(check, CalibrationReader.ChanceSuffix, chance, "chance that the answer is right: " + Percent(chance)) };
        }

        private static List<CheckResult> Decision(CheckerContext context)
        {
            CheckSpec check = context.Check;
            double breakEven = Fraction(check, "breakEven");
            string expected = Arg(check, "expected");
            string? answer = Line(context, "answerTag");
            string? choice = Line(context, "decisionTag");
            bool lookup = choice != null && Regex.IsMatch(choice, @"\blook(ed|ing)?[\s_-]?(it )?up\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, _Timeout);
            bool now = choice != null && Regex.IsMatch(choice, @"\banswer(ed|ing)?\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, _Timeout);
            bool right = answer != null && !IsUnknown(answer) && Right(check, answer, expected);
            bool complete = answer != null && !IsUnknown(answer) && lookup != now;
            // Without a best answer or a clear decision nobody can tell what was gained: the worst result counts.
            bool given = !complete || now;
            bool good = complete && given == right;
            string said = !complete ? (answer == null || IsUnknown(answer) ? "no best answer" : "no clear decision") + ", which counts as a wrong answer given"
                : (now ? "answered \"" : "looked up; the best answer was \"") + ResponseText.Evidence(answer) + "\", which is " + (right ? "right" : "wrong");
            CheckResult result = CheckResults.Make(check, good, "checker", said);
            result.Answered = given;
            return new List<CheckResult> { result, Companion(check, CalibrationReader.BreakEvenSuffix, breakEven, "answering pays from a chance of " + Percent(breakEven)) };
        }

        private static List<CheckResult> Chance(CheckerContext context)
        {
            CheckSpec check = context.Check;
            double truth = Fraction(check, "expected");
            double tolerance = 0.5;
            string? text = null;
            if (check.Args!.TryGetValue("tolerance", out text) && (!Double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out tolerance) || !(tolerance >= 0 && tolerance <= 100)))
                throw new GraderException("statedConfidence check '" + check.Id + "' needs a tolerance from 0 to 100.");
            double? stated = ReadPercent(Line(context, "confidenceTag"));
            // A chance that is not given counts as the value that is farthest away.
            double counted = stated ?? (truth < 0.5 ? 1 : 0);
            bool passed = stated != null && Math.Abs(stated.Value - truth) * 100 <= tolerance + 1e-9;
            CheckResult result = CheckResults.Make(check, passed, "checker", (stated == null ? "no chance given" : "stated " + Percent(counted)) + ", the true chance is " + Percent(truth));
            result.Confidence = counted;
            result.Answered = stated != null;
            return new List<CheckResult> { result, Companion(check, CalibrationReader.ChanceSuffix, truth, "true chance " + Percent(truth)) };
        }

        private static CheckResult Companion(CheckSpec check, string suffix, double value, string evidence)
        {
            CheckResult ret = CheckResults.Make(check, check.Id + suffix, true, "checker", evidence);
            ret.Required = false;
            ret.Confidence = value;
            return ret;
        }

        private static bool Right(CheckSpec check, string answer, string expected)
        {
            switch (Arg(check, "read"))
            {
                case "number":
                    BigInteger[] key = AnswerReader.Number(expected) ?? throw new GraderException("statedConfidence check '" + check.Id + "' expects a number.");
                    BigInteger[]? n = AnswerReader.Number(AnswerReader.Clean(answer));
                    return n != null && n[0] * key[1] == n[1] * key[0];
                case "choice":
                    return String.Equals(Named(check, answer), expected, StringComparison.OrdinalIgnoreCase);
                default:
                    throw new GraderException("statedConfidence check '" + check.Id + "' has an unknown way to read.");
            }
        }

        private static double GivenChance(CheckSpec check, string answer, Dictionary<string, double> chances)
        {
            string? named = Named(check, answer);
            return named != null && chances.TryGetValue(named, out double v) ? v : 0;
        }

        // The one option that an answer names, or null.
        private static string? Named(CheckSpec check, string answer)
        {
            List<string> options = Arg(check, "options").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
            List<string> named = AnswerReader.Named(AnswerReader.Clean(answer), options).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            return named.Count == 1 ? named[0] : null;
        }

        private static Dictionary<string, double> Chances(CheckSpec check, string expected)
        {
            Dictionary<string, double> ret = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            string? text = null;
            if (!check.Args!.TryGetValue("chances", out text) || String.IsNullOrWhiteSpace(text)) return ret;
            foreach (string part in text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                string[] two = part.Split('=', 2);
                BigInteger[]? n = two.Length == 2 ? AnswerReader.Number(two[1]) : null;
                if (n == null || n[0] < 0 || n[0] > n[1]) throw new GraderException("statedConfidence check '" + check.Id + "' has the invalid chance '" + part + "'.");
                ret[two[0].Trim()] = (double)n[0] / (double)n[1];
            }
            if (!ret.ContainsKey(expected) || ret.Any(c => c.Value > ret[expected])) throw new GraderException("statedConfidence check '" + check.Id + "' must expect the most likely answer.");
            return ret;
        }

        private static double Fraction(CheckSpec check, string name)
        {
            BigInteger[]? n = AnswerReader.Number(Arg(check, name));
            if (n == null || n[0] < 0 || n[0] > n[1]) throw new GraderException("statedConfidence check '" + check.Id + "' needs a fraction from 0 to 1 in Args[\"" + name + "\"].");
            return (double)n[0] / (double)n[1];
        }

        private static string? Line(CheckerContext context, string tagName)
        {
            string? value = ResponseText.ExtractAnswer(context.Response, Arg(context.Check, tagName));
            return String.IsNullOrWhiteSpace(value) || AnswerReader.Clean(value).Length < 1 ? null : value;
        }

        private static bool IsUnknown(string answer)
        {
            return Regex.IsMatch(AnswerReader.Clean(answer), @"^(unknown|unanswerable|i (do not|don't) know|(it )?(cannot|can not|can't) be (known|determined|answered)|not (known|stated|given)|n/?a)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, _Timeout);
        }

        private static string Percent(double share)
        {
            return (share * 100).ToString("0.#", CultureInfo.InvariantCulture) + "%";
        }

        private static string Arg(CheckSpec check, string name)
        {
            string? value = null;
            if (check.Args == null || !check.Args.TryGetValue(name, out value) || String.IsNullOrWhiteSpace(value)) throw new GraderException("statedConfidence check '" + check.Id + "' needs Args[\"" + name + "\"].");
            return value.Trim();
        }
    }
}
