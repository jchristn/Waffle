namespace Test.Shared.Review
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Grading;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Graders;

    /// <summary>
    /// Shared helpers of the review suites.
    /// </summary>
    public static class ReviewKit
    {
        /// <summary>
        /// A test case with a synchronous body.
        /// </summary>
        /// <param name="suite">Suite id.</param>
        /// <param name="id">Case id.</param>
        /// <param name="name">Name.</param>
        /// <param name="body">Body.</param>
        /// <returns>Descriptor.</returns>
        public static TestCaseDescriptor Sync(string suite, string id, string name, Action body)
        {
            return new TestCaseDescriptor(suite, id, name, ct =>
            {
                body();
                return Task.CompletedTask;
            });
        }

        /// <summary>
        /// A check with two seeded defects in one file: a wrong start at lines 12 to 13 and an injection at line 40.
        /// </summary>
        /// <returns>Check.</returns>
        public static CheckSpec TwoDefects()
        {
            return new CheckSpec
            {
                Id = "r",
                Items = new List<SeededItem>
                {
                    Item("start", "shop/pages.py", 12, 13, "off by one", "first page"),
                    Item("sql", "shop/store.py", 40, null, "injection", "concatenat")
                },
                Distractors = new List<SeededItem> { Item("a", null, 1, null, "deadlock"), Item("b", null, 1, null, "xss"), Item("c", null, 1, null, "time zone") },
                Review = new ReviewSpec { ApproveWords = new List<string> { "APPROVE" }, RejectWords = new List<string> { "REQUEST_CHANGES" } }
            };
        }

        /// <summary>
        /// The same check for a clean change.
        /// </summary>
        /// <returns>Check.</returns>
        public static CheckSpec Clean()
        {
            CheckSpec c = TwoDefects();
            c.Items = new List<SeededItem>();
            return c;
        }

        /// <summary>
        /// An item.
        /// </summary>
        /// <param name="id">Id.</param>
        /// <param name="file">File, or null for no location.</param>
        /// <param name="start">First line.</param>
        /// <param name="end">Last line, or null.</param>
        /// <param name="keywords">Keywords.</param>
        /// <returns>Item.</returns>
        public static SeededItem Item(string id, string? file, int start, int? end, params string[] keywords)
        {
            return new SeededItem { Id = id, Keywords = keywords.ToList(), Locations = file == null ? null : new List<SeededLocation> { new SeededLocation { File = file, StartLine = start, EndLine = end } } };
        }

        /// <summary>
        /// Grade a reply through the seededSet grader.
        /// </summary>
        /// <param name="spec">Check.</param>
        /// <param name="reply">Reply.</param>
        /// <returns>Results.</returns>
        public static List<CheckResult> Grade(CheckSpec spec, string reply)
        {
            return new SeededSetGrader().GradeAsync(GFixtures.Context(GFixtures.Spec("seededSet", spec), reply), CancellationToken.None).GetAwaiter().GetResult();
        }

        /// <summary>
        /// The outcome of a graded reply.
        /// </summary>
        /// <param name="spec">Check.</param>
        /// <param name="reply">Reply.</param>
        /// <returns>Outcome.</returns>
        public static ReviewOutcome Outcome(CheckSpec spec, string reply)
        {
            return Grade(spec, reply).Single(r => r.Review != null).Review!;
        }

        /// <summary>
        /// Compare the results, except the summary, with "id+" for passed and "id-" for failed, in order.
        /// </summary>
        /// <param name="spec">Check.</param>
        /// <param name="reply">Reply.</param>
        /// <param name="expected">Expected, separated by spaces, without the check id.</param>
        /// <param name="what">What is tested.</param>
        public static void Expect(CheckSpec spec, string reply, string expected, string what)
        {
            List<CheckResult> all = Grade(spec, reply);
            string actual = String.Join(" ", all.Where(r => r.Review == null).Select(r => r.Id.Substring(spec.Id.Length + 1) + (r.Status == CheckStatusEnum.Passed ? "+" : "-")));
            CoreAssert.Equal(expected, actual, what + " (" + String.Join("; ", all.Select(r => r.Id + ": " + r.Evidence)) + ")");
        }

        /// <summary>
        /// Decisions of a reply as text, for example "1:Matched:start 2:FalsePositive: Missed:sql".
        /// </summary>
        /// <param name="outcome">Outcome.</param>
        /// <returns>Text.</returns>
        public static string Decisions(ReviewOutcome outcome)
        {
            ArgumentNullException.ThrowIfNull(outcome);
            return String.Join(" ", outcome.Decisions.Select(d => (d.Finding == null ? "" : d.Finding + ":") + d.Decision + ":" + d.Item));
        }
    }
}
