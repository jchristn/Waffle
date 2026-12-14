namespace Test.Shared.Tui
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Cli.Tui;
    using Waffle.Reporting;

    /// <summary>
    /// Several hand-built reports for the results screens: three models, one with a history of four reports, one
    /// incomplete report and one run with a different seed.
    /// </summary>
    public static class ResultsSampleData
    {
        /// <summary>
        /// A report built from <see cref="TuiSampleData.Report"/> with another model, date and scores.
        /// </summary>
        /// <param name="model">Model.</param>
        /// <param name="day">Day of December 2026.</param>
        /// <param name="instructions">Instructions score.</param>
        /// <param name="context">Context score.</param>
        /// <param name="seed">Seed.</param>
        /// <param name="complete">False for an incomplete report.</param>
        /// <returns>Report.</returns>
        public static EvaluationReport Report(string model, int day, double instructions, double context, int seed, bool complete)
        {
            EvaluationReport r = TuiSampleData.Report(complete);
            r.RunId = "wfr_" + model.Replace(".", "", StringComparison.Ordinal) + day.ToString("00", CultureInfo.InvariantCulture);
            r.StartedUtc = new DateTime(2026, 12, day, 9, 30, 0, DateTimeKind.Utc);
            r.Subject.Model = model;
            r.Subject.ServedModel = model;
            r.Settings.Seed = seed;
            r.Settings.Label = day % 2 == 0 ? "nightly" : "";
            r.Dimensions[0].Score = instructions;
            r.Dimensions[0].Low = Math.Max(0, instructions - 0.06);
            r.Dimensions[0].High = Math.Min(1, instructions + 0.06);
            r.Dimensions[1].Score = context;
            r.Dimensions[1].Low = Math.Max(0, context - 0.05);
            r.Dimensions[1].High = Math.Min(1, context + 0.05);
            double overall = Math.Round((instructions + context) / 2, 2);
            r.Overall.Score = overall;
            r.Overall.Low = Math.Max(0, overall - 0.04);
            r.Overall.High = Math.Min(1, overall + 0.04);
            return r;
        }

        /// <summary>
        /// The sample reports, as summaries with the full reports attached (so <c>ReportIndex.SetItems</c> caches them).
        /// </summary>
        /// <param name="directory">Folder used in the paths (files are not written).</param>
        /// <returns>Summaries.</returns>
        public static List<ReportSummary> Summaries(string directory)
        {
            List<EvaluationReport> reports = new List<EvaluationReport>
            {
                Report("qwen-test", 1, 0.62, 0.80, 1234, true),
                Report("qwen-test", 4, 0.68, 0.84, 1234, true),
                Report("qwen-test", 8, 0.72, 0.90, 1234, true),
                Report("qwen-test", 12, 0.70, 0.93, 1234, true),
                Report("llama-small", 6, 0.55, 0.71, 1234, true),
                Report("llama-small", 11, 0.58, 0.74, 1234, false),
                Report("gemma-mini", 10, 0.91, 0.86, 99, true)
            };
            return reports.Select(r => ReportSummary.From(System.IO.Path.Combine(directory, r.RunId + ".json"), r)).ToList();
        }
    }
}
