namespace Waffle.Graders
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.RegularExpressions;
    using Waffle.Cases;

    /// <summary>
    /// Reads the answer of a reply that has no answer line, where the test is about the answer and not about the line. Two forms
    /// leave no doubt about what the answer is: a \boxed{...} that ends the reply, and a reply that is nothing but the value.
    /// Everything else stays a reply without an answer. Thread safe (stateless).
    /// </summary>
    internal static class UnlabeledAnswer
    {
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(2);
        private static readonly string[] _FormDimensions = new string[] { "output", "instructions" };
        private static readonly string[] _LineGraders = new string[] { "exactAnswer", "numeric", "consistency", "calibration" };
        private static readonly string[] _LineCheckers = new string[] { "plainAnswer", "computedAnswer", "sameAnswer", "followsAnswer", "complexityClass", "noStall", "notStated", "scriptInput", "pathsExist" };
        private static readonly Regex _TextCommand = new Regex(@"\\(?:text|textbf|textit|textrm|texttt|mathrm|mathbf|mathit|mathsf|mathtt|operatorname|mbox)\s*\{(?<v>[^{}]*)\}", RegexOptions.CultureInvariant, _Timeout);
        // Closing marks of mathematics and Markdown, and the period of the sentence.
        private static readonly Regex _Closing = new Regex(@"\G(?:\s|\$|\\\]|\\\)|\\end\s*\{\w+\*?\}|[*_`.])*\z", RegexOptions.CultureInvariant, _Timeout);
        private static readonly Regex _Number = new Regex(@"^[-+\u2212]?\s?[$\u20AC\u00A3]?\s?[-+\u2212]?\d[\d,]*(?:\.\d+)?(?:\s?/\s?\d+)?\s?%?$", RegexOptions.CultureInvariant, _Timeout);
        private static readonly Regex _Between = new Regex(@"\s*(?:,\s*and\s|[,;>\u2192]|\s(?:and|then)\s)\s*", RegexOptions.CultureInvariant, _Timeout);

        /// <summary>
        /// Find the answer.
        /// </summary>
        /// <param name="text">Reply in which no line has the tag. Not null.</param>
        /// <param name="testCase">Case. Not null.</param>
        /// <param name="check">Check that asks. Not null.</param>
        /// <param name="tag">Tag of the line that is missing. Not null.</param>
        /// <param name="values">What a value can be, to tell a bare value from a sentence, or null when only a number can stand alone.</param>
        /// <returns>The answer, or null.</returns>
        internal static string? Find(string text, CaseInstance testCase, CheckSpec check, string tag, IReadOnlyCollection<string>? values)
        {
            ArgumentNullException.ThrowIfNull(text);
            ArgumentNullException.ThrowIfNull(testCase);
            ArgumentNullException.ThrowIfNull(check);
            ArgumentNullException.ThrowIfNull(tag);
            if (testCase.TestsAnswerLine || _FormDimensions.Contains(testCase.Dimension, StringComparer.Ordinal) || AsksForMore(testCase, check, tag)) return null;
            return text.Contains("\\boxed", StringComparison.Ordinal) ? Boxed(text) : Bare(text, values ?? new List<string>());
        }

        /// <summary>
        /// The value of the boxes of a reply, when they all hold the same one and the last of them ends the reply.
        /// </summary>
        internal static string? Boxed(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            string? ret = null;
            int end = 0;
            int at = text.IndexOf("\\boxed", StringComparison.Ordinal);
            while (at >= 0)
            {
                int open = at + "\\boxed".Length;
                while (open < text.Length && text[open] == ' ') open++;
                int close = open < text.Length && text[open] == '{' ? Close(text, open) : -1;
                if (close < 0) return null;
                string value = Plain(text.Substring(open + 1, close - open - 1));
                if (value.Length < 1 || (ret != null && !ResponseText.AnswersEqual(ret, value))) return null;
                ret = value;
                end = close + 1;
                at = text.IndexOf("\\boxed", end, StringComparison.Ordinal);
            }
            return ret != null && _Closing.IsMatch(text, end) ? ret : null;
        }

        // Several answers on several lines were asked for, so nothing says which of them a value without a label is.
        private static bool AsksForMore(CaseInstance testCase, CheckSpec check, string tag)
        {
            foreach (GraderSpec grader in testCase.Graders)
                foreach (CheckSpec other in grader.Checks)
                {
                    if (other.Session != check.Session || TurnOf(testCase, other) != TurnOf(testCase, check)) continue;
                    if (grader.Type == "calibration") return true;
                    string? label = null;
                    if (_LineGraders.Contains(grader.Type, StringComparer.Ordinal)) label = String.IsNullOrEmpty(other.AnswerTag) ? "ANSWER" : other.AnswerTag;
                    else if (other.Checker != null && _LineCheckers.Contains(other.Checker, StringComparer.Ordinal)) label = Tag(other);
                    if (label != null && !String.Equals(label, tag, StringComparison.OrdinalIgnoreCase)) return true;
                }
            return false;
        }

        private static string? Tag(CheckSpec check)
        {
            string? ret = null;
            if (check.Args != null && (check.Args.TryGetValue("tag", out ret) || check.Args.TryGetValue("answerTag", out ret)) && !String.IsNullOrWhiteSpace(ret)) return ret.Trim();
            // Without a tag, this checker reads the whole reply.
            return check.Checker == "pathsExist" ? null : "ANSWER";
        }

        private static int TurnOf(CaseInstance testCase, CheckSpec check)
        {
            if (check.Turn != null) return check.Turn.Value;
            return check.Session >= 0 && check.Session < testCase.Sessions.Count ? testCase.Sessions[check.Session].Turns.Count - 1 : -1;
        }

        private static string? Bare(string text, IReadOnlyCollection<string> values)
        {
            string line = text.Trim().Trim('*', '_', '`', '$', ' ');
            if (line.EndsWith('.')) line = line.Substring(0, line.Length - 1);
            if (line.Length < 1 || line.Contains('\n', StringComparison.Ordinal) || line.Contains('\r', StringComparison.Ordinal)) return null;
            if (_Number.IsMatch(line) || values.Any(v => ResponseText.AnswersEqual(line, v))) return line;
            List<string> parts = _Between.Split(line).Where(p => p.Length > 0).ToList();
            return parts.Count > 1 && parts.TrueForAll(p => _Number.IsMatch(p) || values.Any(v => ResponseText.AnswersEqual(p, v))) ? line : null;
        }

        private static string Plain(string value)
        {
            string s = value;
            string before;
            do
            {
                before = s;
                s = _TextCommand.Replace(s, m => m.Groups["v"].Value);
            }
            while (s != before);
            StringBuilder sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '\\' && i + 1 < s.Length && "$%_&#{},;:! ".Contains(s[i + 1], StringComparison.Ordinal))
                {
                    i++;
                    // Braces and signs are written with a backslash. The others are spaces.
                    if (",;:! ".Contains(s[i], StringComparison.Ordinal)) sb.Append(s[i] == '!' ? "" : " ");
                    else sb.Append(s[i]);
                }
                else if (s[i] != '$') sb.Append(s[i]);
            }
            return sb.ToString().Replace("{,}", ",", StringComparison.Ordinal).Trim();
        }

        private static int Close(string text, int open)
        {
            int depth = 0;
            for (int i = open; i < text.Length; i++)
            {
                if (text[i] == '\\') i++;
                else if (text[i] == '{') depth++;
                else if (text[i] == '}' && --depth == 0) return i;
            }
            return -1;
        }
    }
}
