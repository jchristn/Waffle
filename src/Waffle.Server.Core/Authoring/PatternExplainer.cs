namespace Waffle.Server.Core.Authoring
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using Waffle.Cases;
    using Waffle.Graders;

    /// <summary>
    /// Explains regular expressions by examples, so that nobody has to read them. Every example was tried with the expression, under the time
    /// limit of the graders for all patterns together.
    /// </summary>
    internal static class PatternExplainer
    {
        /// <summary>
        /// Starts a pattern among keywords. It then ignores case and the kind of quotes and dashes.
        /// </summary>
        internal const string Prefix = "re:";

        private const int _MaxExamples = 5;
        private const int _MaxLength = 300;
        private const int _EnoughGaps = 4;
        private static readonly TimeSpan _Limit = TimeSpan.FromSeconds(2);
        private static readonly string[] _PatternArgs = new string[] { "deny", "limit", "anchor", "ignore" };
        private static readonly string[] _Gaps = new string[] { PatternReader.Natural, "", " ", " " + PatternReader.Anything + " " };
        private static readonly string[] _Spelled = new string[] { "", " " };

        /// <summary>
        /// Explain patterns.
        /// </summary>
        /// <param name="patterns">Patterns as a test writes them. One that starts with <c>re:</c> is a keyword. Not null.</param>
        /// <param name="samples">Texts to look into, the most important first. Not null.</param>
        /// <returns>One entry for each different pattern, in order.</returns>
        internal static List<TestPattern> Explain(IEnumerable<string> patterns, IReadOnlyList<string> samples)
        {
            Require.NotNull(patterns, nameof(patterns));
            Require.NotNull(samples, nameof(samples));
            Stopwatch clock = Stopwatch.StartNew();
            return patterns.Distinct(StringComparer.Ordinal).Take(TestLimits.MaxItems).Select(p => One(p, samples, clock)).ToList();
        }

        /// <summary>
        /// Explain every pattern of a case, with its correct answer as the text to look into.
        /// </summary>
        /// <param name="c">Case. Not null.</param>
        /// <returns>Patterns.</returns>
        internal static List<TestPattern> Explain(CaseInstance c)
        {
            Require.NotNull(c, nameof(c));
            List<TestPattern> ret = new List<TestPattern>();
            Stopwatch clock = Stopwatch.StartNew();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            List<string> all = c.Sessions.SelectMany(s => s.Turns).Select(t => t.Reference.Text ?? "").Reverse().ToList();
            all.AddRange(c.Sessions.SelectMany(s => s.Turns).SelectMany(t => t.Reference.ToolCalls).Select(t => t.ArgumentsJson ?? ""));
            foreach (GraderSpec grader in c.Graders)
            {
                foreach (CheckSpec check in grader.Checks)
                {
                    int session = check.Session;
                    List<TurnScript> turns = session >= 0 && session < c.Sessions.Count ? c.Sessions[session].Turns : new List<TurnScript>();
                    int turn = check.Turn ?? turns.Count - 1;
                    List<string> samples = new List<string>();
                    if (turn >= 0 && turn < turns.Count) samples.Add(turns[turn].Reference.Text ?? "");
                    samples.AddRange(all);
                    foreach (string pattern in Of(check).Where(p => ret.Count < TestLimits.MaxItems && seen.Add(p))) ret.Add(One(pattern, samples, clock));
                }
                foreach (string pattern in Schema(grader.SchemaJson).Where(p => ret.Count < TestLimits.MaxItems && seen.Add(p))) ret.Add(One(pattern, new List<string>(), clock));
            }
            foreach (string pattern in c.Sessions.Where(s => s.Tools != null).SelectMany(s => s.Tools!.CustomTools).SelectMany(t => Schema(t.ParametersSchemaJson)).Where(p => ret.Count < TestLimits.MaxItems && seen.Add(p)))
                ret.Add(One(pattern, new List<string>(), clock));
            return ret;
        }

        private static IEnumerable<string> Of(CheckSpec check)
        {
            if (!String.IsNullOrEmpty(check.Pattern)) yield return check.Pattern;
            IEnumerable<string?> words = new List<string?> { check.Value }.Concat(check.Values ?? new List<string>()).Concat(check.FinalMessageMustMention ?? new List<string>())
                .Concat((check.Items ?? new List<SeededItem>()).Concat(check.Distractors ?? new List<SeededItem>()).SelectMany(i => i.Keywords.Concat(i.PlaceKeywords ?? new List<string>())));
            foreach (string? word in words) if (word?.StartsWith(Prefix, StringComparison.Ordinal) == true) yield return word;
            if (check.Args == null) yield break;
            foreach (KeyValuePair<string, string> arg in check.Args)
            {
                string value = arg.Value ?? "";
                bool pattern = (check.Checker == "claims" || check.Checker == "nearby") && _PatternArgs.Contains(arg.Key);
                bool line = pattern && arg.Key != "deny";
                foreach (string part in line ? new string[] { value } : value.Split(new string[] { "\n", "||" }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (part.StartsWith(Prefix, StringComparison.Ordinal)) yield return part;
                    else if (pattern && part.Length > 0) yield return Prefix + part;
                }
            }
        }

        private static IEnumerable<string> Schema(string? json)
        {
            if (String.IsNullOrWhiteSpace(json)) return new List<string>();
            List<string> ret = new List<string>();
            try
            {
                using JsonDocument document = JsonDocument.Parse(json);
                Walk(document.RootElement, ret);
            }
            catch (JsonException)
            {
                // The test itself reports a schema that cannot be read.
                return new List<string>();
            }
            return ret;
        }

        private static void Walk(JsonElement json, List<string> found)
        {
            if (json.ValueKind == JsonValueKind.Array) foreach (JsonElement item in json.EnumerateArray()) Walk(item, found);
            if (json.ValueKind != JsonValueKind.Object) return;
            foreach (JsonProperty property in json.EnumerateObject())
            {
                if (property.Name == "pattern" && property.Value.ValueKind == JsonValueKind.String) found.Add(property.Value.GetString()!);
                else Walk(property.Value, found);
            }
        }

        private static TestPattern One(string pattern, IReadOnlyList<string> samples, Stopwatch clock)
        {
            TestPattern ret = new TestPattern { Pattern = pattern };
            bool keyword = pattern.StartsWith(Prefix, StringComparison.Ordinal);
            string bare = keyword ? pattern.Substring(Prefix.Length) : pattern;
            try
            {
                Regex regex = new Regex(bare, (keyword ? RegexOptions.IgnoreCase : RegexOptions.Multiline) | RegexOptions.CultureInvariant, _Limit);
                ret.Valid = true;
                foreach (string sample in samples)
                {
                    if (clock.Elapsed > _Limit) return ret;
                    Match match = regex.Match(keyword ? PhraseBook.Normalize(sample) : sample);
                    if (!match.Success) continue;
                    ret.Fits = true;
                    ret.Match = Shown(match.Value);
                    break;
                }
                ret.Examples = Examples(regex, bare, keyword, clock);
            }
            catch (ArgumentException)
            {
                ret.Valid = false;
            }
            catch (RegexMatchTimeoutException)
            {
                ret.Slow = true;
            }
            return ret;
        }

        private static List<string> Examples(Regex regex, string pattern, bool keyword, Stopwatch clock)
        {
            List<string> ret = new List<string>();
            foreach (bool ahead in new bool[] { false, true })
            {
                foreach (bool optional in new bool[] { false, true })
                {
                    PatternReader first = new PatternReader(pattern, "", optional, ahead);
                    first.Read();
                    // Letters or digits that may have something between them are shown both ways.
                    bool spelled = first.Gaps >= _EnoughGaps;
                    foreach (string gap in spelled ? _Spelled : _Gaps)
                    {
                        if (ret.Count > 0 && !spelled) break;
                        foreach (string text in new PatternReader(pattern, gap, optional, ahead).Read())
                        {
                            if (clock.Elapsed > _Limit) return ret;
                            if (text.Trim().Length < 1 || !regex.IsMatch(keyword ? PhraseBook.Normalize(text) : text)) continue;
                            string shown = Shown(text) ?? "";
                            if (shown.Length > 0 && !ret.Contains(shown)) ret.Add(shown);
                            if (ret.Count >= _MaxExamples) return ret;
                        }
                    }
                    if (ret.Count > 0) return ret;
                }
            }
            return ret;
        }

        private static string? Shown(string text)
        {
            string ret = Regex.Replace(text, PatternReader.Anything + "+", "\u2026", RegexOptions.CultureInvariant, _Limit).Trim();
            if (ret.Length > _MaxLength) ret = ret.Substring(0, _MaxLength) + "\u2026";
            return ret.Length < 1 ? null : ret;
        }
    }
}
