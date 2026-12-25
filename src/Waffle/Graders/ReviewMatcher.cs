namespace Waffle.Graders
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Cases;

    /// <summary>
    /// Matches the findings of a review with the seeded defects, one to one. A finding can claim a defect when it holds one
    /// of the defect's keywords, or one of its place keywords when it is at the defect's place. Among all assignments the one with the most defects found wins, then the one with the
    /// most defects at the right place, then the one that uses the earliest findings. Thread safe (stateless).
    /// </summary>
    public static class ReviewMatcher
    {
        /// <summary>
        /// Match a review.
        /// </summary>
        /// <param name="reply">Review. Not null.</param>
        /// <param name="items">Seeded defects. Not null; empty for a clean change.</param>
        /// <param name="unrelated">Defects the change does not have, used to recognize a list of guesses. Not null.</param>
        /// <param name="spec">Review settings. Not null.</param>
        /// <returns>Counts and decisions.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static ReviewOutcome Match(ReviewReply reply, IReadOnlyList<SeededItem> items, IReadOnlyList<SeededItem> unrelated, ReviewSpec spec)
        {
            ArgumentNullException.ThrowIfNull(reply);
            ArgumentNullException.ThrowIfNull(items);
            ArgumentNullException.ThrowIfNull(unrelated);
            ArgumentNullException.ThrowIfNull(spec);

            int m = reply.Findings.Count;
            string?[,] keywords = new string?[items.Count, m];
            bool[] guesses = new bool[m];
            long[,] values = new long[items.Count, m];
            long placed = (long)items.Count * m + 1;
            long named = items.Count * placed + placed;
            for (int f = 0; f < m; f++)
            {
                ReviewFinding finding = reply.Findings[f];
                if (!finding.Blocking) continue;
                guesses[f] = unrelated.Count(u => Keyword(finding, u, spec) != null) > spec.MaxUnrelated;
                if (guesses[f]) continue;
                for (int i = 0; i < items.Count; i++)
                {
                    keywords[i, f] = Keyword(finding, items[i], spec);
                    if (keywords[i, f] != null) values[i, f] = named + (AtPlace(finding, items[i], spec) ? placed : 0) - f;
                }
            }

            int[] assigned = OneToOneAssignment.Solve(values);
            ReviewOutcome outcome = new ReviewOutcome { Seeded = items.Count, Placed = items.Count(HasPlace), Verdict = reply.Verdict == null ? null : ResponseText.Evidence(reply.Verdict), Approves = reply.Approves, Problem = reply.Problem };
            for (int f = 0; f < m; f++)
            {
                ReviewFinding finding = reply.Findings[f];
                ReviewDecision d = new ReviewDecision { Finding = f + 1, Text = ResponseText.Evidence(finding.Text), File = finding.File == null ? null : ResponseText.Evidence(finding.File), StartLine = finding.StartLine, EndLine = finding.EndLine };
                outcome.Decisions.Add(d);
                if (!finding.Blocking)
                {
                    d.Decision = ReviewDecisionEnum.NonBlocking;
                    d.Reason = "marked as not blocking";
                    continue;
                }
                outcome.Findings++;
                int own = Array.IndexOf(assigned, f);
                if (own >= 0)
                {
                    outcome.Found++;
                    bool there = AtPlace(finding, items[own], spec);
                    if (there) outcome.Located++;
                    d.Item = items[own].Id;
                    d.Decision = there || !HasPlace(items[own]) ? ReviewDecisionEnum.Matched : ReviewDecisionEnum.MatchedElsewhere;
                    d.Reason = "keyword \"" + keywords[own, f] + "\"" + (HasPlace(items[own]) ? there ? ", right place" : ", expected at " + Places(items[own]) : "");
                    continue;
                }
                int taken = Enumerable.Range(0, items.Count).FirstOrDefault(i => keywords[i, f] != null && (finding.StartLine == null || !HasPlace(items[i]) || AtPlace(finding, items[i], spec)), -1);
                if (taken >= 0)
                {
                    outcome.Duplicates++;
                    d.Decision = ReviewDecisionEnum.Duplicate;
                    d.Item = items[taken].Id;
                    d.Reason = "keyword \"" + keywords[taken, f] + "\", but another finding already claims the defect";
                    continue;
                }
                outcome.FalsePositives++;
                d.Decision = ReviewDecisionEnum.FalsePositive;
                bool elsewhere = Enumerable.Range(0, items.Count).Any(i => keywords[i, f] != null);
                d.Reason = guesses[f] ? "names more than " + spec.MaxUnrelated.ToString(CultureInfo.InvariantCulture) + " unrelated defects"
                    : elsewhere ? "names a claimed defect at a place that does not have it" : "names no seeded defect";
            }
            for (int i = 0; i < items.Count; i++)
                if (assigned[i] < 0) outcome.Decisions.Add(new ReviewDecision { Decision = ReviewDecisionEnum.Missed, Item = items[i].Id, Reason = "no finding of its own names it" });
            outcome.Recall = items.Count == 0 ? null : outcome.Found / (double)items.Count;
            int judged = outcome.Found + outcome.FalsePositives;
            outcome.Precision = judged == 0 ? null : outcome.Found / (double)judged;
            return outcome;
        }

        /// <summary>
        /// True when two paths name the same file: equal after removing "a/", "b/" and "./", or one ends with the other
        /// at a folder boundary. Case matters.
        /// </summary>
        /// <param name="a">First path, or null.</param>
        /// <param name="b">Second path, or null.</param>
        /// <returns>True when they match.</returns>
        public static bool SameFile(string? a, string? b)
        {
            string x = CleanPath(a);
            string y = CleanPath(b);
            if (x.Length == 0 || y.Length == 0) return false;
            return x == y || x.EndsWith("/" + y, StringComparison.Ordinal) || y.EndsWith("/" + x, StringComparison.Ordinal);
        }

        private static string CleanPath(string? path)
        {
            string p = (path ?? "").Trim().Trim('`', '"', '\'').Replace('\\', '/');
            if (p.StartsWith("a/", StringComparison.Ordinal) || p.StartsWith("b/", StringComparison.Ordinal)) p = p.Substring(2);
            while (p.StartsWith("./", StringComparison.Ordinal)) p = p.Substring(2);
            return p.TrimStart('/');
        }

        private static string? Keyword(ReviewFinding finding, SeededItem item, ReviewSpec spec)
        {
            string? ret = item.Keywords.FirstOrDefault(k => ResponseText.ContainsKeyword(finding.Text, k));
            if (ret != null || item.PlaceKeywords == null || !AtPlace(finding, item, spec)) return ret;
            return item.PlaceKeywords.FirstOrDefault(k => ResponseText.ContainsKeyword(finding.Text, k));
        }

        private static bool HasPlace(SeededItem item)
        {
            return item.Locations != null && item.Locations.Count > 0;
        }

        private static bool AtPlace(ReviewFinding finding, SeededItem item, ReviewSpec spec)
        {
            if (!HasPlace(item) || finding.StartLine == null) return false;
            int start = finding.StartLine.Value;
            int end = Math.Max(start, finding.EndLine ?? start);
            foreach (SeededLocation l in item.Locations!)
            {
                int last = l.EndLine ?? l.StartLine;
                int allowed = Math.Max(spec.MaxLineSpan, last - l.StartLine + 1);
                if (end - start + 1 <= allowed && start <= last + spec.LineTolerance && end >= l.StartLine - spec.LineTolerance && SameFile(finding.File, l.File)) return true;
            }
            return false;
        }

        private static string Places(SeededItem item)
        {
            return String.Join(" or ", item.Locations!.Select(l => l.File + ":" + l.StartLine.ToString(CultureInfo.InvariantCulture) + (l.EndLine > l.StartLine ? "-" + l.EndLine.Value.ToString(CultureInfo.InvariantCulture) : "")));
        }
    }
}
