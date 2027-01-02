namespace Test.Shared.Review
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Reflection;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Graders;
    using Waffle.Suites;

    /// <summary>
    /// Compares the matcher of reviews with people: every file in Data/reviews holds a reply and a person's label for each of
    /// its findings. The suite counts how often the matcher agrees.
    /// </summary>
    public static class LabeledReviewTests
    {
        private const string _Suite = "Graders-LabeledReviews";

        // Lowest share of right credits among the credits given, and of credits given among those due.
        private const double _Lowest = 0.95;

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Labeled reviews", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Agreement", "The matcher credits the findings that people credit: precision and recall of at least 0.95", async ct =>
                {
                    List<LabeledReview> reviews = Files().Select(f => LabeledReview.Parse(f, Read(f))).ToList();
                    CoreAssert.True(reviews.Count >= 12, "files: " + reviews.Count);
                    int right = 0;
                    int given = 0;
                    int due = 0;
                    List<string> different = new List<string>();
                    foreach (LabeledReview r in reviews)
                    {
                        CheckSpec check = await Check(r, ct).ConfigureAwait(false);
                        ReviewReply reply = ReviewReplyParser.Parse(r.Reply, check.Review!);
                        string problem = Problem(r, check, reply);
                        CoreAssert.True(problem.Length < 1, problem);
                        ReviewOutcome outcome = ReviewMatcher.Match(reply, check.Items!, check.Distractors!, check.Review!);
                        foreach (ReviewDecision d in outcome.Decisions.Where(d => d.Finding > 0))
                        {
                            string label = r.Labels[d.Finding!.Value];
                            string matched = d.Decision == ReviewDecisionEnum.Matched || d.Decision == ReviewDecisionEnum.MatchedElsewhere ? d.Item! : d.Decision == ReviewDecisionEnum.Duplicate ? LabeledReview.Duplicate : LabeledReview.None;
                            bool credited = matched != LabeledReview.None && matched != LabeledReview.Duplicate;
                            bool deserved = label != LabeledReview.None && label != LabeledReview.Duplicate;
                            if (credited) given++;
                            if (deserved) due++;
                            if (credited && matched == label) right++;
                            if (matched != label) different.Add(r.File + " finding " + d.Finding + ": a person says " + label + ", the matcher " + matched + " (" + d.Reason + ")");
                        }
                    }
                    double precision = right / (double)given;
                    double recall = right / (double)due;
                    CoreAssert.True(precision >= _Lowest && recall >= _Lowest, "precision " + precision.ToString("0.000", CultureInfo.InvariantCulture) + ", recall " + recall.ToString("0.000", CultureInfo.InvariantCulture) + " over " + reviews.Count + " replies:\n" + String.Join("\n", different));
                }),
                ReviewKit.Sync(_Suite, "Format", "A file with a mistake is refused with a message that names it", () =>
                {
                    const string head = "template: t\nseed: 1\nvariant: 2\nsource: a person\ndefects: a, b\nfinding 1: a\n";
                    LabeledReview r = LabeledReview.Parse("x", "# note\n" + head + "---\nreply\n---\nmore\n");
                    CoreAssert.Equal("t 1 2 a person a,b 1=a|reply\n---\nmore", r.Template + " " + r.Seed + " " + r.Variant + " " + r.Source + " " + String.Join(",", r.Defects) + " " + String.Join(",", r.Labels.Select(l => l.Key + "=" + l.Value)) + "|" + r.Reply, "all parts");
                    foreach (string bad in new string[] { head + "reply", head + "finding 1: b\n---\n", head + "finding x: b\n---\n", head + "color: red\n---\n", "template: t\n---\nreply", "no colon\n---\nreply", head.Replace("seed: 1", "seed: one", StringComparison.Ordinal) + "---\nreply" })
                        CoreAssert.Throws<FormatException>(() => LabeledReview.Parse("x", bad), bad);
                    CoreAssert.Throws<ArgumentException>(() => LabeledReview.Parse(" ", head), "no name");
                    CoreAssert.Throws<ArgumentNullException>(() => LabeledReview.Parse("x", null!), "no text");
                })
            });
        }

        // What is wrong with the labels, in words that say what to write. Empty when nothing is.
        private static string Problem(LabeledReview r, CheckSpec check, ReviewReply reply)
        {
            List<string> ids = check.Items!.Select(i => i.Id).ToList();
            if (!ids.OrderBy(i => i, StringComparer.Ordinal).SequenceEqual(r.Defects.OrderBy(i => i, StringComparer.Ordinal))) return r.File + ": the case has the defects " + (ids.Count < 1 ? LabeledReview.None : String.Join(", ", ids)) + ", and the file says " + String.Join(", ", r.Defects) + ". The generator has changed, or a number in the head is wrong.";
            List<string> options = ids.Append(LabeledReview.None).Append(LabeledReview.Duplicate).ToList();
            List<int> numbers = Enumerable.Range(1, reply.Findings.Count).ToList();
            if (numbers.SequenceEqual(r.Labels.Keys) && r.Labels.Values.All(options.Contains)) return "";
            return r.File + " needs one line for each finding, with one of " + String.Join(", ", options) + ":\n" + String.Join("\n", numbers.Select(n => "finding " + n + ": " + (r.Labels.ContainsKey(n) ? r.Labels[n] : "?") + "    <- " + reply.Findings[n - 1].Text)) + "\nThe defects are:\n" + String.Join("\n", check.Items!.Select(i => "- " + i.Id + ": " + i.Description));
        }

        private static async Task<CheckSpec> Check(LabeledReview r, CancellationToken token)
        {
            WaffleEvaluator evaluator = new WaffleEvaluator();
            LoadedSuites loaded = await evaluator.LoadSuitesAsync(new EvaluationRequest(), token).ConfigureAwait(false);
            List<CaseInstance> cases = evaluator.GenerateCases(loaded, WaffleEvaluator.Select(loaded, new List<string> { r.Template }), r.Variant + 1, r.Seed, 1000000).Where(c => c.TemplateId == r.Template).ToList();
            CoreAssert.True(cases.Count > r.Variant, r.File + ": there is no variant " + r.Variant + " of " + r.Template);
            return cases[r.Variant].Graders[0].Checks[0];
        }

        private static List<string> Files()
        {
            return typeof(LabeledReviewTests).Assembly.GetManifestResourceNames().Where(n => n.StartsWith("reviews/", StringComparison.Ordinal)).OrderBy(n => n, StringComparer.Ordinal).ToList();
        }

        private static string Read(string name)
        {
            using (Stream s = typeof(LabeledReviewTests).Assembly.GetManifestResourceStream(name)!)
            using (StreamReader reader = new StreamReader(s))
            {
                return reader.ReadToEnd();
            }
        }
    }
}
