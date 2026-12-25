namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.RegularExpressions;

    /// <summary>
    /// seededSet: the output must mention the seeded items, with few false positives and a right verdict. Thread safe
    /// (stateless).
    /// </summary>
    internal static class SeededSetTaskGrader
    {
        private const int _KeptFalsePositives = 100;
        private static readonly TimeSpan _Limit = TimeSpan.FromSeconds(2);
        private static readonly Regex _ListItem = new Regex(@"^ {0,3}(?:[-*+]|\d{1,9}[.)])\s+(?<text>\S.*)$", RegexOptions.CultureInvariant, _Limit);
        private static readonly Regex _Numbered = new Regex(@"^ {0,3}\d{1,9}[.)]\s", RegexOptions.CultureInvariant, _Limit);
        private static readonly Regex _TopBullet = new Regex(@"^[-*+]\s", RegexOptions.CultureInvariant, _Limit);
        private static readonly Regex _BoldHeading = new Regex(@"^\*\*(?<text>[^*]+)\*\*:?$", RegexOptions.CultureInvariant, _Limit);
        private static readonly Regex _Nothing = new Regex(@"^(?:none|n/?a|nothing|no (?:\w+ )?(?:findings?|defects?|issues?|problems?|violations?)(?: (?:was |were )?found)?)\W*$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, _Limit);
        private static readonly string[] _OptionalHeadings = new string[] { "non-blocking", "nonblocking", "optional", "suggestion", "nitpick", "nits", "improvement", "strength", "resolved", "praise" };
        private static readonly string[] _OptionalItems = new string[] { "(non-blocking)", "non-blocking", "optional", "nit:", "nitpick", "nit " };

        internal static void Grade(PackGrader grader, IReadOnlyList<string> verdicts, IPackVerdictReader? reader, string output, TaskResult result)
        {
            ArgumentNullException.ThrowIfNull(grader);
            ArgumentNullException.ThrowIfNull(verdicts);
            ArgumentNullException.ThrowIfNull(output);
            ArgumentNullException.ThrowIfNull(result);
            result.Outcome = TaskOutcomeEnum.Failed;
            if (String.IsNullOrWhiteSpace(output))
            {
                result.Score = 0;
                result.Reason = "there is no output";
                result.Summary = "no output to grade";
                result.Missed = grader.Seeded.Select(s => s.Id).ToList();
                return;
            }

            PackVerdictReading? reading = null;
            if (reader != null)
            {
                try
                {
                    reading = reader.Read(output, verdicts) ?? throw new InvalidOperationException("it returned nothing");
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // The host's own code. Its mistakes are not the subject's.
                    result.Outcome = TaskOutcomeEnum.CouldNotRun;
                    result.Reason = "the verdict reader '" + grader.VerdictReader + "' failed: " + ex.Message;
                    result.Summary = "the verdict reader failed";
                    return;
                }
            }
            List<string> lines = Prose(reading?.Findings ?? output);
            // With a reader of the host's own, a line with the usual tag is prose like any other.
            List<string> findings = Findings(lines, grader.FindingSections, reader == null ? grader.VerdictTag : null);
            foreach (PackSeededItem item in grader.Seeded)
            {
                string? hit = findings.FirstOrDefault(f => Mentions(f, item));
                if (hit == null && grader.MatchAnywhere) hit = lines.FirstOrDefault(l => Mentions(l, item));
                if (hit != null) result.Matched.Add(new PackSeededMatch { Id = item.Id, Text = PackOutput.Head(hit.Trim(), 300) });
                else result.Missed.Add(item.Id);
            }
            foreach (string finding in findings)
            {
                if (grader.Seeded.Any(item => Mentions(finding, item))) continue;
                result.FalsePositiveCount++;
                if (result.FalsePositives.Count < _KeptFalsePositives) result.FalsePositives.Add(PackOutput.Head(finding, 300));
            }
            result.FindingCount = findings.Count;
            List<string> said = reader == null ? PackVerdict.Values(lines, grader.VerdictTag) : new List<string>();
            result.Verdict = reader == null ? PackVerdict.Settle(said, verdicts) : PackVerdict.Known(reading?.Verdict, verdicts) ?? reading?.Verdict;

            int matched = result.Matched.Count;
            List<string> reasons = new List<string>();
            if (grader.ExpectedVerdicts.Count > 0 && (result.Verdict == null || !grader.ExpectedVerdicts.Any(v => PackVerdict.Normalize(v) == PackVerdict.Normalize(result.Verdict))))
                reasons.Add("the verdict is " + (result.Verdict ?? (said.Count < 1 ? "missing" : "unclear (" + PackOutput.Head(String.Join(", ", said), 100) + ")")) + ", not " + String.Join(" or ", grader.ExpectedVerdicts));
            if (matched < (grader.MinMatched ?? grader.Seeded.Count)) reasons.Add("found " + matched + " of " + grader.Seeded.Count + " seeded items, missing " + String.Join(", ", result.Missed));
            if (result.FalsePositiveCount > grader.MaxFalsePositives) reasons.Add(result.FalsePositiveCount + " findings match nothing that was seeded, and at most " + grader.MaxFalsePositives + " may");
            result.Score = grader.Seeded.Count > 0 ? (double)matched / grader.Seeded.Count : reasons.Count < 1 ? 1 : 0;
            if (reasons.Count < 1) result.Outcome = TaskOutcomeEnum.Passed;
            result.Reason = String.Join("; ", reasons);
            result.Summary = "found " + matched + " of " + grader.Seeded.Count + ", " + result.FalsePositiveCount + " false, verdict " + (result.Verdict ?? "none");
        }

        internal static List<string> Prose(string output)
        {
            ArgumentNullException.ThrowIfNull(output);
            List<string> ret = new List<string>();
            char fence = '\0';
            foreach (string raw in output.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                string t = raw.Trim();
                bool ticks = t.StartsWith("```", StringComparison.Ordinal);
                bool tildes = t.StartsWith("~~~", StringComparison.Ordinal);
                if (fence == '\0' && (ticks || tildes)) fence = ticks ? '`' : '~';
                else if ((fence == '`' && ticks) || (fence == '~' && tildes)) fence = '\0';
                else if (fence == '\0') ret.Add(raw.TrimEnd());
            }
            return ret;
        }

        internal static List<string> Findings(IReadOnlyList<string> lines, IReadOnlyList<string> sections, string? verdictTag)
        {
            ArgumentNullException.ThrowIfNull(lines);
            ArgumentNullException.ThrowIfNull(sections);
            List<string> ret = new List<string>();
            StringBuilder current = new StringBuilder();
            string heading = "";
            int headingLevel = 0;
            bool inSection = false;
            bool underNumber = false;
            foreach (string line in lines)
            {
                string t = line.Trim();
                if (verdictTag != null && PackVerdict.ValueOf(line, verdictTag) != null)
                {
                    Flush(current, ret);
                    continue;
                }
                int level = HeadingLevel(t);
                if (level > 0)
                {
                    string text = HeadingText(t);
                    bool wanted = sections.Any(s => text.Contains(s, StringComparison.OrdinalIgnoreCase));
                    Flush(current, ret);
                    if (inSection && !wanted && level > headingLevel)
                    {
                        // A smaller heading inside a findings section starts the next finding.
                        current.Append(text);
                        continue;
                    }
                    heading = text;
                    headingLevel = level;
                    inSection = wanted;
                    underNumber = false;
                    continue;
                }
                if (sections.Count > 0)
                {
                    if (!inSection || t.Length < 1) continue;
                    // A numbered line starts a finding. So does a bullet that is not a detail of a numbered finding.
                    bool numbered = _Numbered.IsMatch(line);
                    if (numbered || (!underNumber && _TopBullet.IsMatch(line)))
                    {
                        // "The defects are:" introduces the list and is not a finding.
                        if (current.Length > 0 && current[current.Length - 1] == ':' && !_ListItem.IsMatch(current.ToString())) current.Clear();
                        Flush(current, ret);
                    }
                    if (numbered) underNumber = true;
                    if (current.Length > 0) current.Append(' ');
                    current.Append(t);
                    continue;
                }
                if (_OptionalHeadings.Any(w => heading.Contains(w, StringComparison.OrdinalIgnoreCase))) continue;
                Match item = _ListItem.Match(line);
                if (item.Success)
                {
                    Flush(current, ret);
                    current.Append(item.Groups["text"].Value.Trim());
                }
                else if (t.Length < 1) Flush(current, ret);
                else if (current.Length > 0) current.Append(' ').Append(t);
            }
            Flush(current, ret);
            return ret;
        }

        private static bool Mentions(string text, PackSeededItem item)
        {
            string normal = String.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            return item.Keywords.Any(k => normal.Contains(String.Join(' ', k.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)), StringComparison.OrdinalIgnoreCase));
        }

        private static int HeadingLevel(string trimmed)
        {
            int level = 0;
            while (level < trimmed.Length && trimmed[level] == '#') level++;
            if (level > 0) return level <= 6 && trimmed.Length > level && trimmed[level] == ' ' ? level : 0;
            return _BoldHeading.IsMatch(trimmed) ? 7 : 0;
        }

        private static string HeadingText(string trimmed)
        {
            return trimmed.Trim('#', '*', ':', ' ');
        }

        private static void Flush(StringBuilder current, List<string> findings)
        {
            string text = current.ToString().Trim();
            current.Clear();
            string bare = text.TrimStart('-', '*', '+', ' ', '_');
            if (bare.Length < 1 || _Nothing.IsMatch(bare) || _OptionalItems.Any(o => bare.StartsWith(o, StringComparison.OrdinalIgnoreCase))) return;
            findings.Add(text);
        }
    }
}
