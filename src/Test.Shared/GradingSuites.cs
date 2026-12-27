namespace Test.Shared
{
    using System.Collections.Generic;
    using Test.Shared.Grading;
    using Touchstone.Core;

    /// <summary>
    /// Aggregates the grader, scoring, judge, report and comparison suites.
    /// </summary>
    public static class GradingSuites
    {
        /// <summary>
        /// Every suite of this group, with fresh descriptors.
        /// </summary>
        /// <returns>Suites.</returns>
        public static List<TestSuiteDescriptor> All()
        {
            return new List<TestSuiteDescriptor>
            {
                JsonSchemaTests.Suite(),
                ConstraintsTests.Suite(),
                ExactNumericTests.Suite(),
                ReplyFormTests.Suite(),
                SeededSetTests.Suite(),
                TranscriptTests.Suite(),
                DiffTests.Suite(),
                CalibrationGraderTests.Suite(),
                CheckerTests.Suite(),
                ScoringTests.Suite(),
                JudgeTests.Suite(),
                ReportTests.JsonSuite(),
                ReportTests.MarkdownSuite(),
                CompareTests.Suite()
            };
        }
    }
}
