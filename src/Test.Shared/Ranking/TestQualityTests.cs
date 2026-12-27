namespace Test.Shared.Ranking
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Ranking;

    /// <summary>
    /// Solve rate, discrimination and flags of tests.
    /// </summary>
    public static class TestQualityTests
    {
        private const string _Suite = "Ranking-TestQuality";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Quality of tests", new List<TestCaseDescriptor>
            {
                Case("Flags", "Each flag is set where it belongs and nowhere else", Flags),
                Case("Numbers", "Solve rate and discrimination agree with their definitions", Numbers),
                Case("FewModels", "Nothing is said about fewer than five models", FewModels),
                Case("AlikeRuns", "Only runs with the same tests are put together, one of each model", AlikeRuns),
                Case("OnceIsEnough", "A case that a model passed in one trial is not one that nobody solves", OnceIsEnough)
            });
        }

        // Model m solves the templates below m + 2 of the first six. Template 6 is solved by nobody, 7 by all, 8 only by the weak ones.
        private static List<RankingRun> Runs(int models)
        {
            return Enumerable.Range(0, models).Select(m => RankingData.Run("m" + m, new List<string> { "code" }, 9, 2, (d, t, c) => t < 6 ? (t < m + 1 ? 1 : 0) : t == 6 ? 0 : t == 7 ? 1 : m < 2 ? 1 : 0)).ToList();
        }

        private static void Flags()
        {
            List<TestQualityRow> rows = TestQuality.Compute(Runs(5));
            List<TestQualityRow> templates = rows.Where(r => r.CaseId == null).ToList();
            CoreAssert.Equal(9, templates.Count, "templates");
            CoreAssert.Equal(18, rows.Count(r => r.CaseId != null), "cases");
            CoreAssert.Equal("code.t0 everybodySolves|code.t5 nobodySolves review|code.t6 nobodySolves review|code.t7 everybodySolves|code.t8 negativeDiscrimination review",
                String.Join("|", templates.Where(r => r.Flags.Count > 0).Select(r => r.Template + " " + String.Join(",", r.Flags) + (r.Review ? " review" : ""))), "flags");
            CoreAssert.True(rows.Where(r => r.CaseId != null).All(r => !r.Review), "a person looks at templates");
        }

        private static void Numbers()
        {
            List<RankingRun> runs = Runs(6);
            foreach (TestQualityRow row in TestQuality.Compute(runs))
            {
                List<double> own = new List<double>();
                List<double> rest = new List<double>();
                foreach (RankingRun run in runs)
                {
                    List<RankingCase> mine = run.Cases.Where(c => row.CaseId == null ? c.Template == row.Template : c.CaseId == row.CaseId).ToList();
                    own.Add(mine.Average(c => c.Score!.Value));
                    rest.Add(run.Cases.Except(mine).Average(c => c.Score!.Value));
                }
                CoreAssert.True(Math.Abs(row.SolveRate - own.Average()) < 1e-12 && Math.Abs(row.MeanScore - own.Average()) < 1e-12 && row.Models == 6, "solve rate of " + row.Template);
                double a = own.Average();
                double b = rest.Average();
                double spread = Math.Sqrt(own.Sum(x => (x - a) * (x - a)) * rest.Sum(x => (x - b) * (x - b)));
                double? expected = spread < 1e-9 ? null : Enumerable.Range(0, 6).Sum(i => (own[i] - a) * (rest[i] - b)) / spread;
                CoreAssert.True((expected == null) == (row.Discrimination == null) && Math.Abs((expected ?? 0) - (row.Discrimination ?? 0)) < 1e-9, "discrimination of " + row.Template + ": " + row.Discrimination + " and " + expected);
            }
        }

        private static void FewModels()
        {
            CoreAssert.Equal(0, TestQuality.Compute(Runs(4)).Count, "four models");
            CoreAssert.Equal(0, TestQuality.Compute(new List<RankingRun>()).Count, "no models");
            List<RankingRun> runs = Runs(5);
            runs[0].Cases.RemoveAll(c => c.Template == "code.t3");
            CoreAssert.True(TestQuality.Compute(runs).All(r => r.Template != "code.t3"), "a template that one of five did not have");
        }

        private static void AlikeRuns()
        {
            List<RankingRun> runs = Runs(5);
            RankingRun other = Runs(6)[5];
            other.Seed = 8;
            RankingRun version = Runs(7)[6];
            version.Suites[0].Version = 1;
            RankingRun older = Runs(1)[0];
            older.StartedUtc = older.StartedUtc.AddDays(-1);
            older.Id = "older";
            CoreAssert.True(TestQuality.Compute(runs.Concat(new RankingRun[] { other, version, older })).All(r => r.Models == 5), "five models with the same tests");
        }

        private static void OnceIsEnough()
        {
            List<RankingRun> runs = Runs(5);
            foreach (RankingCase c in runs[0].Cases.Where(c => c.Template == "code.t6")) c.SolvedOnce = true;
            CoreAssert.True(TestQuality.Compute(runs).Where(r => r.Template == "code.t6").All(r => !r.Flags.Contains(TestFlags.NobodySolves) && r.SolveRate == 0), "solved in one trial of three");
        }

        private static TestCaseDescriptor Case(string id, string name, Action run)
        {
            return new TestCaseDescriptor(_Suite, id, name, ct =>
            {
                run();
                return Task.CompletedTask;
            });
        }
    }
}
