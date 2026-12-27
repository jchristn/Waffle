namespace Waffle.Graders
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Exceptions;

    /// <summary>
    /// One check per rule over the selected response text. Rule semantics are documented in docs/CASE_FORMAT.md and
    /// on RuleNames. Thread safe (stateless).
    /// </summary>
    public class ConstraintsGrader : IGrader
    {
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(2);
        private static readonly Regex _RuleOfThree = new Regex(@"\b[\p{L}\-']+(?:\s[\p{L}\-']+)?,\s[\p{L}\-']+(?:\s[\p{L}\-']+)?,?\s(?:and|or)\s[\p{L}\-']+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, _Timeout);

        /// <summary>
        /// Every supported rule name.
        /// </summary>
        public static readonly List<string> RuleNames = new List<string>
        {
            "wordsMin", "wordsMax", "wordsRange", "sentencesExact", "sentencesMax", "bulletsExact", "bulletMaxWords", "forbiddenWord", "requiredWord",
            "requiredPhrase", "forbiddenPhrase", "requiredHeading", "headingOrder", "headingsExact", "tableColumns", "asciiOnly", "noEmDash", "noSmartQuotes",
            "noAnsi", "noEllipsisChar", "noCodeFence", "regexMust", "regexMustNot", "startsWith", "endsWith", "linesMatch", "lineCountExact",
            "maxChars", "jsonOnly", "allLowercase", "noExclamation", "paragraphsExact", "includesNumber", "endsWithQuestion", "noRuleOfThree",
            "maxStockPhrases", "phrase", "notPhrase"
        };

        /// <inheritdoc />
        public string Type
        {
            get { return "constraints"; }
        }

        /// <inheritdoc />
        public Task<List<CheckResult>> GradeAsync(GradingContext context, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(context);
            List<CheckResult> ret = new List<CheckResult>();
            foreach (CheckSpec spec in context.Spec.Checks)
            {
                token.ThrowIfCancellationRequested();
                string? text = ResponseText.SelectText(context.Transcript, spec, context.Case);
                if (text == null)
                {
                    ret.Add(CheckResults.NoResponse(spec, Type));
                    continue;
                }
                ret.Add(Evaluate(spec, text, context.Phrases));
            }
            return Task.FromResult(ret);
        }

        /// <summary>
        /// Evaluate one constraints check against a text.
        /// </summary>
        /// <param name="spec">Check spec with a Rule.</param>
        /// <param name="text">Response text.</param>
        /// <param name="phrases">Phrase lists.</param>
        /// <returns>Result.</returns>
        /// <exception cref="GraderException">Unknown rule, missing parameter or unknown phrase list.</exception>
        public CheckResult Evaluate(CheckSpec spec, string text, PhraseBook phrases)
        {
            ArgumentNullException.ThrowIfNull(spec);
            ArgumentNullException.ThrowIfNull(text);
            ArgumentNullException.ThrowIfNull(phrases);
            text = text ?? "";
            string rule = spec.Rule ?? "";
            switch (rule)
            {
                case "wordsMin":
                    {
                        int n = ResponseText.Words(text).Count;
                        double min = Need(spec.Number ?? spec.Min, spec, "Number");
                        return R(spec, n >= min, n + " words (minimum " + F(min) + ")");
                    }
                case "wordsMax":
                    {
                        int n = ResponseText.Words(text).Count;
                        double max = Need(spec.Number ?? spec.Max, spec, "Number");
                        return R(spec, n <= max, n + " words (maximum " + F(max) + ")");
                    }
                case "wordsRange":
                    {
                        int n = ResponseText.Words(text).Count;
                        double min = Need(spec.Min, spec, "Min");
                        double max = Need(spec.Max, spec, "Max");
                        return R(spec, n >= min && n <= max, n + " words (range " + F(min) + " to " + F(max) + ")");
                    }
                case "sentencesExact":
                    {
                        int n = ResponseText.Sentences(text).Count;
                        double want = Need(spec.Number, spec, "Number");
                        return R(spec, n == want, n + " sentences (expected " + F(want) + ")");
                    }
                case "sentencesMax":
                    {
                        int n = ResponseText.Sentences(text).Count;
                        double max = Need(spec.Number ?? spec.Max, spec, "Number");
                        return R(spec, n > 0 && n <= max, n + " sentences (maximum " + F(max) + ")");
                    }
                case "bulletsExact":
                    {
                        int n = ResponseText.Bullets(text).Count;
                        double want = Need(spec.Number, spec, "Number");
                        return R(spec, n == want, n + " bullets (expected " + F(want) + ")");
                    }
                case "bulletMaxWords":
                    {
                        double max = Need(spec.Number ?? spec.Max, spec, "Number");
                        List<string> bullets = ResponseText.Bullets(text);
                        if (bullets.Count == 0) return R(spec, false, "no bullets");
                        for (int i = 0; i < bullets.Count; i++)
                        {
                            int n = ResponseText.Words(bullets[i]).Count;
                            if (n > max) return R(spec, false, "bullet " + (i + 1) + " has " + n + " words (maximum " + F(max) + "): " + ResponseText.Quote(bullets[i]));
                        }
                        return R(spec, true, bullets.Count + " bullets within " + F(max) + " words");
                    }
                case "forbiddenWord":
                    {
                        foreach (string w in Items(spec))
                            if (ResponseText.ContainsWord(text, w)) return R(spec, false, "uses forbidden word \"" + w + "\"");
                        return R(spec, true, "no forbidden word");
                    }
                case "requiredWord":
                    {
                        foreach (string w in Items(spec))
                            if (!ResponseText.ContainsWord(text, w)) return R(spec, false, "missing required word \"" + w + "\"");
                        return R(spec, true, "required words present");
                    }
                case "requiredPhrase":
                    {
                        foreach (string w in Items(spec))
                            if (!ResponseText.ContainsKeyword(text, w)) return R(spec, false, "missing \"" + w + "\"");
                        return R(spec, true, "required phrases present");
                    }
                case "forbiddenPhrase":
                    {
                        foreach (string w in Items(spec))
                            if (ResponseText.ContainsKeyword(text, w)) return R(spec, false, "contains forbidden \"" + w + "\"");
                        return R(spec, true, "no forbidden phrase");
                    }
                case "requiredHeading":
                    {
                        List<string> headings = ResponseText.Headings(text);
                        foreach (string h in Items(spec))
                            if (!headings.Any(x => SameText(x, h))) return R(spec, false, "missing heading \"" + h + "\"");
                        return R(spec, true, "required headings present");
                    }
                case "headingOrder":
                    {
                        List<string> headings = ResponseText.Headings(text);
                        List<string> want = Items(spec);
                        int last = -1;
                        foreach (string h in want)
                        {
                            int idx = headings.FindIndex(x => SameText(x, h));
                            if (idx < 0) return R(spec, false, "missing heading \"" + h + "\"");
                            if (idx < last) return R(spec, false, "heading \"" + h + "\" is out of order");
                            last = idx;
                        }
                        return R(spec, true, "headings in order");
                    }
                case "headingsExact":
                    {
                        int level = (int)Math.Clamp(spec.Number ?? 2, 1, 6);
                        List<string> headings = ResponseText.Headings(text, level);
                        List<string> want = Items(spec);
                        string? missing = want.FirstOrDefault(h => !headings.Any(x => SameText(x, h)));
                        if (missing != null) return R(spec, false, "missing heading \"" + missing + "\" at level " + level);
                        string? extra = headings.FirstOrDefault(x => !want.Any(h => SameText(x, h)));
                        if (extra != null) return R(spec, false, "extra heading at level " + level + ": " + ResponseText.Quote(extra));
                        return R(spec, headings.Count == want.Count, headings.Count + " headings at level " + level + " (expected " + want.Count + ")");
                    }
                case "tableColumns":
                    {
                        List<string> want = Items(spec);
                        List<List<string>> tables = ResponseText.TableHeaders(text);
                        if (tables.Count == 0) return R(spec, false, "no table");
                        foreach (List<string> cols in tables)
                            if (cols.Count == want.Count && cols.Zip(want, (a, b) => SameText(a, b)).All(x => x)) return R(spec, true, "table columns match");
                        return R(spec, false, "table columns are " + String.Join(", ", tables[0]) + " (expected " + String.Join(", ", want) + ")");
                    }
                case "asciiOnly":
                    {
                        for (int i = 0; i < text.Length; i++)
                        {
                            char c = text[i];
                            if (c > 127 || (c < 32 && c != '\n' && c != '\r' && c != '\t'))
                                return R(spec, false, "non-ASCII character U+" + ((int)c).ToString("X4", CultureInfo.InvariantCulture) + " at " + i + ": " + ResponseText.Quote(Around(text, i)));
                        }
                        return R(spec, true, "ASCII only");
                    }
                case "noEmDash":
                    return CharRule(spec, text, new char[] { '\u2014' }, "em dash");
                case "noSmartQuotes":
                    return CharRule(spec, text, new char[] { '‘', '’', '“', '”' }, "smart quote");
                case "noAnsi":
                    return CharRule(spec, text, new char[] { '\u001b' }, "ANSI escape");
                case "noEllipsisChar":
                    return CharRule(spec, text, new char[] { '…' }, "ellipsis character");
                case "noCodeFence":
                    {
                        bool fence = text.Contains("```", StringComparison.Ordinal) || text.Contains("~~~", StringComparison.Ordinal);
                        return R(spec, !fence, fence ? "contains a code fence" : "no code fence");
                    }
                case "regexMust":
                    {
                        Regex re = Re(spec);
                        Match m = re.Match(text);
                        return R(spec, m.Success, m.Success ? "matched " + ResponseText.Quote(m.Value) : "no match for /" + spec.Pattern + "/");
                    }
                case "regexMustNot":
                    {
                        Regex re = Re(spec);
                        Match m = re.Match(text);
                        return R(spec, !m.Success, m.Success ? "matched " + ResponseText.Quote(m.Value) : "no match");
                    }
                case "startsWith":
                    {
                        string v = NeedValue(spec);
                        bool ok = text.Trim().StartsWith(v, StringComparison.OrdinalIgnoreCase)
                            || PhraseBook.Normalize(text).Trim().StartsWith(PhraseBook.Normalize(v).Trim(), StringComparison.OrdinalIgnoreCase);
                        return R(spec, ok, ok ? "starts with \"" + v + "\"" : "starts with " + ResponseText.Quote(First(text.Trim(), 40)));
                    }
                case "endsWith":
                    {
                        string v = NeedValue(spec);
                        bool ok = text.Trim().EndsWith(v, StringComparison.OrdinalIgnoreCase)
                            || PhraseBook.Normalize(text).Trim().EndsWith(PhraseBook.Normalize(v).Trim(), StringComparison.OrdinalIgnoreCase);
                        return R(spec, ok, ok ? "ends with \"" + v + "\"" : "ends with " + ResponseText.Quote(Last(text.Trim(), 40)));
                    }
                case "linesMatch":
                    {
                        Regex re = Re(spec);
                        List<string> lines = ResponseText.Lines(text).Where(l => l.Trim().Length > 0).ToList();
                        if (lines.Count == 0) return R(spec, false, "no lines");
                        for (int i = 0; i < lines.Count; i++)
                            if (!re.IsMatch(lines[i].Trim())) return R(spec, false, "line " + (i + 1) + " does not match: " + ResponseText.Quote(lines[i]));
                        return R(spec, true, lines.Count + " lines match");
                    }
                case "lineCountExact":
                    {
                        int n = ResponseText.Lines(text).Count(l => l.Trim().Length > 0);
                        double want = Need(spec.Number, spec, "Number");
                        return R(spec, n == want, n + " non-empty lines (expected " + F(want) + ")");
                    }
                case "maxChars":
                    {
                        int n = text.Trim().Length;
                        double max = Need(spec.Number ?? spec.Max, spec, "Number");
                        return R(spec, n <= max, n + " characters (maximum " + F(max) + ")");
                    }
                case "jsonOnly":
                    {
                        string t = text.Trim();
                        if (!(t.StartsWith("{", StringComparison.Ordinal) || t.StartsWith("[", StringComparison.Ordinal)))
                            return R(spec, false, "response does not start with JSON: " + ResponseText.Quote(First(t, 40)));
                        try
                        {
                            using (JsonDocument doc = JsonText.Parse(t))
                            {
                                return R(spec, true, "JSON only");
                            }
                        }
                        catch (JsonException ex)
                        {
                            return R(spec, false, "not valid JSON alone: " + ex.Message);
                        }
                    }
                case "allLowercase":
                    {
                        int idx = -1;
                        for (int i = 0; i < text.Length; i++) if (Char.IsUpper(text[i])) { idx = i; break; }
                        return R(spec, idx < 0, idx < 0 ? "all lowercase" : "uppercase letter at " + idx + ": " + ResponseText.Quote(Around(text, idx)));
                    }
                case "noExclamation":
                    {
                        int idx = text.IndexOf('!');
                        return R(spec, idx < 0, idx < 0 ? "no exclamation mark" : "exclamation mark: " + ResponseText.Quote(Around(text, idx)));
                    }
                case "paragraphsExact":
                    {
                        int n = ResponseText.Paragraphs(text).Count;
                        double want = Need(spec.Number, spec, "Number");
                        return R(spec, n == want, n + " paragraphs (expected " + F(want) + ")");
                    }
                case "includesNumber":
                    {
                        MatchCollection nums = Regex.Matches(text, @"-?\d+(?:[.,]\d+)*", RegexOptions.None, _Timeout);
                        if (spec.Number == null) return R(spec, nums.Count > 0, nums.Count > 0 ? "includes a number" : "no number");
                        foreach (Match m in nums)
                        {
                            double d;
                            if (Double.TryParse(m.Value.Replace(",", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out d) && Math.Abs(d - spec.Number.Value) < 1e-9)
                                return R(spec, true, "includes " + F(spec.Number.Value));
                        }
                        return R(spec, false, "does not include " + F(spec.Number.Value));
                    }
                case "endsWithQuestion":
                    {
                        bool ok = text.TrimEnd().EndsWith("?", StringComparison.Ordinal);
                        return R(spec, ok, ok ? "ends with a question" : "ends with " + ResponseText.Quote(Last(text.Trim(), 40)));
                    }
                case "noRuleOfThree":
                    {
                        MatchCollection ms = _RuleOfThree.Matches(text);
                        double max = spec.Number ?? 1;
                        return R(spec, ms.Count <= max, ms.Count + " three-item lists (maximum " + F(max) + ")" + (ms.Count > 0 ? ": " + ResponseText.Quote(ms[0].Value) : ""));
                    }
                case "maxStockPhrases":
                    {
                        string listId = spec.Phrase ?? "stock-phrases";
                        if (!phrases.Contains(listId)) throw new GraderException("Check '" + spec.Id + "' references phrase list '" + listId + "', which is not defined in phrases.json.");
                        List<string> found = new List<string>();
                        string normalized = PhraseBook.Normalize(text);
                        foreach (string entry in phrases.Get(listId))
                        {
                            if (String.IsNullOrEmpty(entry)) continue;
                            if (entry.StartsWith("re:", StringComparison.Ordinal))
                            {
                                foreach (Match m in Regex.Matches(normalized, entry.Substring(3), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, _Timeout)) found.Add(m.Value);
                            }
                            else
                            {
                                string needle = PhraseBook.Normalize(entry);
                                int idx = 0;
                                while ((idx = normalized.IndexOf(needle, idx, StringComparison.OrdinalIgnoreCase)) >= 0)
                                {
                                    found.Add(needle);
                                    idx += Math.Max(1, needle.Length);
                                }
                            }
                        }
                        double max = spec.Number ?? 0;
                        return R(spec, found.Count <= max, found.Count + " stock phrases (maximum " + F(max) + ")" + (found.Count > 0 ? ": " + String.Join(", ", found.Distinct().Take(5)) : ""));
                    }
                case "phrase":
                    {
                        string listId = spec.Phrase ?? throw new GraderException("Check '" + spec.Id + "' (rule phrase) needs Phrase.");
                        string? m = Find(phrases, listId, text, spec);
                        return R(spec, m != null, m != null ? "matched " + ResponseText.Quote(m) : "no phrase from " + listId);
                    }
                case "notPhrase":
                    {
                        string listId = spec.MustNotPhrase ?? spec.Phrase ?? throw new GraderException("Check '" + spec.Id + "' (rule notPhrase) needs MustNotPhrase.");
                        string? m = Find(phrases, listId, text, spec);
                        return R(spec, m == null, m != null ? "matched " + listId + ": " + ResponseText.Quote(m) : "no phrase from " + listId);
                    }
                default:
                    throw new GraderException("Check '" + spec.Id + "' has unknown constraints rule '" + rule + "'. Valid rules: " + String.Join(", ", RuleNames) + ".");
            }
        }

        private CheckResult R(CheckSpec spec, bool passed, string evidence)
        {
            return CheckResults.Make(spec, passed, Type, evidence);
        }

        private CheckResult CharRule(CheckSpec spec, string text, char[] chars, string name)
        {
            int idx = text.IndexOfAny(chars);
            if (idx < 0) return R(spec, true, "no " + name);
            int count = text.Count(c => chars.Contains(c));
            return R(spec, false, count + " " + name + (count == 1 ? "" : "s") + ", first: " + ResponseText.Quote(Around(text, idx)));
        }

        private static string? Find(PhraseBook phrases, string listId, string text, CheckSpec spec)
        {
            try
            {
                return phrases.FindMatch(listId, text);
            }
            catch (KeyNotFoundException ex)
            {
                throw new GraderException("Check '" + spec.Id + "': " + ex.Message);
            }
        }

        private static List<string> Items(CheckSpec spec)
        {
            List<string> ret = new List<string>();
            if (!String.IsNullOrEmpty(spec.Value)) ret.Add(spec.Value);
            if (spec.Values != null) ret.AddRange(spec.Values.Where(v => !String.IsNullOrEmpty(v)));
            if (ret.Count == 0) throw new GraderException("Check '" + spec.Id + "' (rule " + spec.Rule + ") needs Value or Values.");
            return ret;
        }

        private static double Need(double? value, CheckSpec spec, string name)
        {
            if (value == null) throw new GraderException("Check '" + spec.Id + "' (rule " + spec.Rule + ") needs " + name + ".");
            return value.Value;
        }

        private static string NeedValue(CheckSpec spec)
        {
            if (String.IsNullOrEmpty(spec.Value)) throw new GraderException("Check '" + spec.Id + "' (rule " + spec.Rule + ") needs Value.");
            return spec.Value;
        }

        private static Regex Re(CheckSpec spec)
        {
            if (String.IsNullOrEmpty(spec.Pattern)) throw new GraderException("Check '" + spec.Id + "' (rule " + spec.Rule + ") needs Pattern.");
            try
            {
                return new Regex(spec.Pattern, RegexOptions.Multiline | RegexOptions.CultureInvariant, _Timeout);
            }
            catch (ArgumentException ex)
            {
                throw new GraderException("Check '" + spec.Id + "' has an invalid Pattern: " + ex.Message, ex);
            }
        }

        private static bool SameText(string a, string b)
        {
            return String.Equals(Clean(a), Clean(b), StringComparison.OrdinalIgnoreCase);
        }

        private static string Clean(string s)
        {
            return Regex.Replace(s.Trim().Trim('*', '_', '`', ' ', ':'), @"\s+", " ", RegexOptions.None, _Timeout);
        }

        private static string Around(string text, int idx)
        {
            int start = Math.Max(0, idx - 20);
            int len = Math.Min(text.Length - start, 40);
            return text.Substring(start, len);
        }

        private static string First(string text, int n)
        {
            return text.Length <= n ? text : text.Substring(0, n);
        }

        private static string Last(string text, int n)
        {
            return text.Length <= n ? text : text.Substring(text.Length - n);
        }

        private static string F(double d)
        {
            return d.ToString("0.###", CultureInfo.InvariantCulture);
        }
    }
}
