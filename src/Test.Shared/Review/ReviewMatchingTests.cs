namespace Test.Shared.Review
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Graders;
    using Waffle.Hashing;

    /// <summary>
    /// One-to-one matching: best over every assignment, compared with an exhaustive search.
    /// </summary>
    public static class ReviewMatchingTests
    {
        private const string _Suite = "Review-Matching";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Review matching", new List<TestCaseDescriptor>
            {
                ReviewKit.Sync(_Suite, "AssignmentIsBest", "The assignment has the highest value of all assignments in 4000 random tables", () =>
                {
                    SeededRandom random = SeededRandom.From(11, "assignment");
                    for (int n = 0; n < 4000; n++)
                    {
                        int rows = random.Range(0, 5);
                        int columns = random.Range(0, 6);
                        long[,] values = new long[rows, columns];
                        for (int i = 0; i < rows; i++)
                            for (int j = 0; j < columns; j++) values[i, j] = random.Next(3) == 0 ? -random.Next(5) : random.Next(n % 2 == 0 ? 4 : 1000000);
                        int[] got = OneToOneAssignment.Solve(values);
                        CoreAssert.Equal(rows, got.Length, "one entry per row");
                        List<int> used = got.Where(c => c >= 0).ToList();
                        CoreAssert.Equal(used.Count, used.Distinct().Count(), "no column twice");
                        CoreAssert.True(Enumerable.Range(0, rows).All(i => got[i] < 0 || values[i, got[i]] > 0), "nothing without value is assigned");
                        long sum = Enumerable.Range(0, rows).Where(i => got[i] >= 0).Sum(i => values[i, got[i]]);
                        CoreAssert.Equal(Best(values, 0, 0), sum, "table " + n.ToString(CultureInfo.InvariantCulture));
                    }
                    CoreAssert.Throws<ArgumentNullException>(() => OneToOneAssignment.Solve(null!), "null");
                }),
                ReviewKit.Sync(_Suite, "GreedyWouldFail", "A finding that fits two defects leaves the one that only it does not fit", () =>
                {
                    List<SeededItem> items = new List<SeededItem> { ReviewKit.Item("a", null, 1, null, "x"), ReviewKit.Item("b", null, 1, null, "y") };
                    ReviewReply reply = Reply("x and y", "x");
                    ReviewOutcome o = ReviewMatcher.Match(reply, items, new List<SeededItem>(), new ReviewSpec());
                    CoreAssert.Equal("1:Matched:b 2:Matched:a", ReviewKit.Decisions(o), "both are found");
                    items.Reverse();
                    CoreAssert.Equal("1:Matched:b 2:Matched:a", ReviewKit.Decisions(ReviewMatcher.Match(reply, items, new List<SeededItem>(), new ReviewSpec())), "in any order of the items");
                }),
                ReviewKit.Sync(_Suite, "Priorities", "Defects found come first, then places, then the earliest finding", () =>
                {
                    List<SeededItem> items = new List<SeededItem> { ReviewKit.Item("a", "f.py", 10, null, "x"), ReviewKit.Item("b", "f.py", 50, null, "x") };
                    ReviewReply reply = Reply("x", "x");
                    reply.Findings[0].File = reply.Findings[1].File = "f.py";
                    reply.Findings[0].StartLine = 50;
                    reply.Findings[1].StartLine = 10;
                    CoreAssert.Equal("1:Matched:b 2:Matched:a", ReviewKit.Decisions(ReviewMatcher.Match(reply, items, new List<SeededItem>(), new ReviewSpec())), "places decide between equal words");
                    ReviewOutcome first = ReviewMatcher.Match(Reply("x", "x", "x"), new List<SeededItem> { ReviewKit.Item("a", null, 1, null, "x") }, new List<SeededItem>(), new ReviewSpec());
                    CoreAssert.Equal("1:Matched:a 2:Duplicate:a 3:Duplicate:a", ReviewKit.Decisions(first), "the first finding claims it");
                    // The only finding for b is at the place of a. Finding both is worth more than one place.
                    List<SeededItem> tight = new List<SeededItem> { ReviewKit.Item("a", "f.py", 10, null, "x"), ReviewKit.Item("b", "f.py", 50, null, "y") };
                    ReviewReply mixed = Reply("x y", "x");
                    mixed.Findings[0].File = "f.py";
                    mixed.Findings[0].StartLine = 10;
                    CoreAssert.Equal("1:MatchedElsewhere:b 2:MatchedElsewhere:a", ReviewKit.Decisions(ReviewMatcher.Match(mixed, tight, new List<SeededItem>(), new ReviewSpec())), "count before place");
                }),
                ReviewKit.Sync(_Suite, "RandomReviews", "In 1500 random reviews no defect and no finding is used twice, and the counts add up", () =>
                {
                    SeededRandom random = SeededRandom.From(12, "reviews");
                    for (int n = 0; n < 1500; n++)
                    {
                        string[] words = new string[] { "k0", "k1", "k2", "k3" };
                        List<SeededItem> items = Enumerable.Range(0, random.Range(0, 4)).Select(i => ReviewKit.Item("i" + i, random.Next(2) == 0 ? "f.py" : null, 10 * i + 1, null, random.Sample(words, random.Range(1, 3)).ToArray())).ToList();
                        ReviewReply reply = Reply(Enumerable.Range(0, random.Range(0, 5)).Select(f => String.Join(" ", random.Sample(words, random.Range(0, 3)))).ToArray());
                        foreach (ReviewFinding f in reply.Findings)
                        {
                            if (random.Next(4) == 0) continue;
                            f.File = "f.py";
                            f.StartLine = random.Range(1, 40);
                        }
                        ReviewOutcome o = ReviewMatcher.Match(reply, items, new List<SeededItem>(), new ReviewSpec());
                        List<ReviewDecision> matched = o.Decisions.Where(d => d.Decision == ReviewDecisionEnum.Matched || d.Decision == ReviewDecisionEnum.MatchedElsewhere).ToList();
                        CoreAssert.Equal(matched.Count, matched.Select(d => d.Item).Distinct().Count(), "each defect once");
                        CoreAssert.Equal(reply.Findings.Count, o.Found + o.Duplicates + o.FalsePositives, "each finding once");
                        CoreAssert.Equal(items.Count - o.Found, o.Decisions.Count(d => d.Decision == ReviewDecisionEnum.Missed), "missed");
                        long[,] fits = new long[items.Count, reply.Findings.Count];
                        for (int i = 0; i < items.Count; i++)
                            for (int f = 0; f < reply.Findings.Count; f++) fits[i, f] = items[i].Keywords.Any(k => reply.Findings[f].Text.Contains(k, StringComparison.Ordinal)) ? 1 : 0;
                        CoreAssert.Equal(Best(fits, 0, 0), (long)o.Found, "as many defects as any assignment finds");
                    }
                }),
                ReviewKit.Sync(_Suite, "SameFile", "Paths match whole names from the end", () =>
                {
                    foreach (string p in new string[] { "src/a/b.py", "a/src/a/b.py", "b/src/a/b.py", "./src/a/b.py", "/src/a/b.py", "a/b.py", "b.py", "src\\a\\b.py", "`src/a/b.py`", "repo/src/a/b.py" })
                        CoreAssert.True(ReviewMatcher.SameFile(p, "src/a/b.py"), p);
                    foreach (string? p in new string?[] { null, "", " ", "ab.py", "/b.p", "c/b.py", "src/a", "src/a/B.py", "src/a/b.py/x" })
                        CoreAssert.True(!ReviewMatcher.SameFile(p, "src/a/b.py"), p ?? "null");
                    CoreAssert.True(!ReviewMatcher.SameFile("src/mylib/b.py", "lib/b.py") && !ReviewMatcher.SameFile("lib/b.py", "src/mylib/b.py"), "part of a folder name, on either side");
                }),
                ReviewKit.Sync(_Suite, "NullArguments", "Null arguments are refused", () =>
                {
                    ReviewReply r = new ReviewReply { Findings = null! };
                    List<SeededItem> none = new List<SeededItem>();
                    CoreAssert.Equal(0, r.Findings.Count, "null findings become none");
                    CoreAssert.Throws<ArgumentNullException>(() => ReviewMatcher.Match(null!, none, none, new ReviewSpec()), "reply");
                    CoreAssert.Throws<ArgumentNullException>(() => ReviewMatcher.Match(r, null!, none, new ReviewSpec()), "items");
                    CoreAssert.Throws<ArgumentNullException>(() => ReviewMatcher.Match(r, none, null!, new ReviewSpec()), "unrelated");
                    CoreAssert.Throws<ArgumentNullException>(() => ReviewMatcher.Match(r, none, none, null!), "spec");
                })
            });
        }

        private static ReviewReply Reply(params string[] texts)
        {
            return new ReviewReply { Findings = texts.Select(t => new ReviewFinding { Text = t }).ToList() };
        }

        private static long Best(long[,] values, int row, int used)
        {
            if (row == values.GetLength(0)) return 0;
            long best = Best(values, row + 1, used);
            for (int j = 0; j < values.GetLength(1); j++)
                if ((used & (1 << j)) == 0 && values[row, j] > 0) best = Math.Max(best, values[row, j] + Best(values, row + 1, used | (1 << j)));
            return best;
        }
    }
}
