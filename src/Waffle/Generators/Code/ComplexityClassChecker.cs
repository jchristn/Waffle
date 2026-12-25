namespace Waffle.Generators.Code
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Exceptions;
    using Waffle.Graders;

    /// <summary>
    /// complexityClass: the answer line names the expected big-O class. Args: expected (canonical form: 1, log n,
    /// n, n log n, n^2, n^3 or 2^n), optional tag (default ANSWER). Spelling variants are accepted: O(n²), O(n*n),
    /// O(N^2), O(n**2), O(nlogn), O(n log(n)), O(lg n), Θ(n), and the words constant, logarithmic, linear,
    /// linearithmic, quadratic, cubic and exponential.
    /// </summary>
    public class ComplexityClassChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "complexityClass";

        /// <summary>
        /// The canonical classes, in increasing order.
        /// </summary>
        public static readonly IReadOnlyList<string> Classes = new List<string> { "1", "log n", "n", "n log n", "n^2", "n^3", "2^n" };

        private static readonly Dictionary<string, string> _Words = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "constant", "1" }, { "logarithmic", "log n" }, { "linear", "n" }, { "linearithmic", "n log n" }, { "loglinear", "n log n" },
            { "quadratic", "n^2" }, { "cubic", "n^3" }, { "exponential", "2^n" }
        };

        private static readonly Dictionary<string, string> _Compact = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "1", "1" }, { "logn", "log n" }, { "n", "n" }, { "nlogn", "n log n" }, { "lognn", "n log n" }, { "n^2", "n^2" }, { "nn", "n^2" },
            { "n^3", "n^3" }, { "nnn", "n^3" }, { "2^n", "2^n" }
        };

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <summary>
        /// The canonical class an answer names, or null when it names none of them.
        /// </summary>
        /// <param name="answer">Answer text.</param>
        /// <returns>Canonical class or null.</returns>
        public static string? Canonical(string? answer)
        {
            if (String.IsNullOrWhiteSpace(answer)) return null;
            string s = answer.Trim().ToLowerInvariant().Trim('`', '*', '_', '"', '\'', '.', ' ');
            string? word;
            if (_Words.TryGetValue(s, out word)) return word;
            s = s.Replace("²", "^2", StringComparison.Ordinal).Replace("³", "^3", StringComparison.Ordinal).Replace("**", "^", StringComparison.Ordinal);
            StringBuilder sb = new StringBuilder();
            foreach (char ch in s) if (!Char.IsWhiteSpace(ch)) sb.Append(ch);
            s = sb.ToString();
            if (s.StartsWith("big-o", StringComparison.Ordinal)) s = s.Substring(5);
            if (s.StartsWith("θ", StringComparison.Ordinal)) s = "o" + s.Substring(1);
            if (s.StartsWith("theta", StringComparison.Ordinal)) s = "o" + s.Substring(5);
            if (!s.StartsWith("o(", StringComparison.Ordinal)) return null;
            int close = s.LastIndexOf(')');
            if (close < 2) return null;
            s = s.Substring(2, close - 2);
            s = s.Replace("log_2", "log", StringComparison.Ordinal).Replace("log2", "log", StringComparison.Ordinal).Replace("lg", "log", StringComparison.Ordinal);
            s = s.Replace("*", "", StringComparison.Ordinal).Replace("·", "", StringComparison.Ordinal).Replace("×", "", StringComparison.Ordinal);
            s = s.Replace("(", "", StringComparison.Ordinal).Replace(")", "", StringComparison.Ordinal);
            if (s == "n^1") s = "n";
            string? cls;
            return _Compact.TryGetValue(s, out cls) ? cls : null;
        }

        /// <summary>
        /// The display form of a canonical class, for example O(n^2).
        /// </summary>
        /// <param name="canonical">Canonical class.</param>
        /// <returns>Display text.</returns>
        public static string Display(string canonical)
        {
            ArgumentNullException.ThrowIfNull(canonical);
            return "O(" + canonical + ")";
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string? expected;
            if (context.Check.Args == null || !context.Check.Args.TryGetValue("expected", out expected) || !Classes.Contains(expected ?? ""))
                throw new GraderException("complexityClass check '" + context.Check.Id + "' needs Args[\"expected\"], one of " + String.Join(", ", Classes) + ".");
            string? tag;
            if (!context.Check.Args.TryGetValue("tag", out tag) || String.IsNullOrEmpty(tag)) tag = "ANSWER";
            string? answer = ResponseText.ExtractAnswer(context.Response, tag);
            if (answer == null) return new List<CheckResult> { CheckResults.Make(context.Check, false, "checker", "no " + tag + " line") };
            string? got = Canonical(answer);
            bool pass = String.Equals(got, expected, StringComparison.Ordinal);
            string evidence = got == null ? "\"" + answer + "\" is not one of the listed classes" : pass ? "answered " + Display(got) : "answered " + Display(got) + ", expected " + Display(expected!);
            return new List<CheckResult> { CheckResults.Make(context.Check, pass, "checker", evidence) };
        }
    }
}
