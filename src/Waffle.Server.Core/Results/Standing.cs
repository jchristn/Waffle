namespace Waffle.Server.Core.Results
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Graders;
    using Waffle.Reporting;
    using Waffle.Scoring;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// How a run stands before it has a report: its planned cases, and the scores so far, by the same scorer as in the report.
    /// Curves, grids and firm intervals come with the report. Not thread safe.
    /// </summary>
    internal sealed class Standing
    {
        /// <summary>
        /// The interval of a score so far changes with every case, so fewer samples than in the report are enough.
        /// </summary>
        private const int _Resamples = 200;

        /// <summary>
        /// Cases whose rows changed.
        /// </summary>
        internal List<RunCase> Changed { get; } = new List<RunCase>();

        /// <summary>
        /// Rows of the dimensions and sub-dimensions.
        /// </summary>
        internal DimensionRows Rows { get; private set; } = new DimensionRows();

        /// <summary>
        /// The rows of a run that has not started.
        /// </summary>
        /// <param name="run">Run.</param>
        /// <param name="plan">Plan of its cases.</param>
        /// <returns>Rows, with every case in <see cref="Changed" />.</returns>
        internal static Standing Planned(Run run, EvaluationPlan plan)
        {
            Require.NotNull(run, nameof(run));
            Require.NotNull(plan, nameof(plan));
            List<RunCase> cases = new List<RunCase>();
            foreach (PlannedCase planned in plan.Cases)
            {
                cases.Add(new RunCase
                {
                    Id = ResultIds.Case(run.Id, planned.Case.CaseId), TenantId = run.TenantId, RunId = run.Id, Position = cases.Count, CaseKey = planned.Case.CaseId, CaseName = planned.Case.Name, Template = planned.Case.TemplateId, Dimension = planned.Case.Dimension,
                    SubDimension = planned.Case.SubDimension, Kind = ServerJson.EnumText(planned.Case.Kind), Variant = planned.Case.Variant, ParaphraseIndex = planned.Case.ParaphraseIndex,
                    Parameters = new Dictionary<string, string>(planned.Case.Parameters, StringComparer.Ordinal), Status = planned.Applicable ? "notRun" : "notApplicable", Reason = planned.Reason, TrialCount = planned.Trials
                });
            }
            Standing ret = Of(run, cases, new List<Trial>(), new List<Check>(), new HashSet<string>());
            ret.Changed.Clear();
            ret.Changed.AddRange(cases);
            return ret;
        }

        /// <summary>
        /// Work out how a run stands from what is stored of it.
        /// </summary>
        /// <param name="run">Run.</param>
        /// <param name="cases">Rows of its cases. They are updated. Tasks of packs are left out.</param>
        /// <param name="trials">Trials that are stored.</param>
        /// <param name="checks">Checks that are stored.</param>
        /// <param name="active">Ids of the trials at work.</param>
        /// <returns>Rows.</returns>
        internal static Standing Of(Run run, IReadOnlyList<RunCase> cases, IReadOnlyList<Trial> trials, IReadOnlyList<Check> checks, IReadOnlySet<string> active)
        {
            Require.NotNull(run, nameof(run));
            Require.NotNull(cases, nameof(cases));
            Require.NotNull(trials, nameof(trials));
            Require.NotNull(checks, nameof(checks));
            Require.NotNull(active, nameof(active));
            Standing ret = new Standing();
            ILookup<string, Check> byTrial = checks.ToLookup(c => c.TrialId, StringComparer.Ordinal);
            // A trial that runs again has the row of its last attempt until it ends.
            ILookup<string, Trial> byCase = trials.Where(t => !active.Contains(t.Id)).OrderBy(t => t.TrialNumber).ToLookup(t => t.CaseId, StringComparer.Ordinal);
            List<RunCase> own = cases.Where(c => !IsTask(c)).OrderBy(c => c.Position).ToList();
            List<CaseResult> results = new List<CaseResult>();
            foreach (RunCase row in own)
            {
                List<Trial> ended = byCase[row.Id].ToList();
                bool applies = row.Status != "notApplicable";
                results.Add(new CaseResult
                {
                    CaseId = row.CaseKey, Template = row.Template, Dimension = row.Dimension, SubDimension = row.SubDimension, Kind = row.Kind, Variant = row.Variant, ParaphraseIndex = row.ParaphraseIndex,
                    Parameters = row.Parameters, Status = !applies ? "notApplicable" : ended.Any(IsOver) ? "graded" : "notRun", Reason = row.Reason, Trials = ended.ConvertAll(t => Result(t, byTrial[t.Id]))
                });
            }
            ScoringOutput output = ReportScorer.Score(new ScoringInput { Cases = results, Seed = run.Seed ?? 0, JudgeConfigured = run.JudgeId != null, Settings = new ScoringSettings { BootstrapResamples = _Resamples } });
            for (int i = 0; i < own.Count; i++)
            {
                RunCase row = own[i];
                string before = Fingerprint(row);
                Fill(row, results[i], byCase[row.Id].ToList(), Enumerable.Range(1, Math.Max(1, row.TrialCount)).Any(n => active.Contains(ResultIds.Trial(run.Id, row.CaseKey, n))));
                if (Fingerprint(row) != before) ret.Changed.Add(row);
            }
            ret.Rows = DimensionRows.From(run, output.Dimensions, own);
            // The same row each time, so that a page which shows it keeps its place.
            foreach (RunDimension d in ret.Rows.Dimensions) d.Id = ResultIds.Dimension(run.Id, d.Dimension);
            foreach (RunSubDimension s in ret.Rows.SubDimensions) s.Id = ResultIds.SubDimension(run.Id, s.Dimension, s.SubDimension);
            return ret;
        }

        /// <summary>
        /// Whether a case is a task of a pack, which has a result of its own.
        /// </summary>
        /// <param name="row">Case.</param>
        /// <returns>True for a task.</returns>
        internal static bool IsTask(RunCase row)
        {
            return Require.NotNull(row, nameof(row)).CaseKey.StartsWith("pack:", StringComparison.Ordinal);
        }

        private static bool IsOver(Trial trial)
        {
            return trial.Status == "graded" || trial.Status == "error";
        }

        private static void Fill(RunCase row, CaseResult result, List<Trial> ended, bool works)
        {
            row.CompletedTrials = ended.Count(IsOver);
            row.ErrorCount = ended.Count(t => t.Status == "error");
            row.DurationMs = ended.Sum(t => t.DurationMs);
            row.InputTokens = ended.Sum(t => t.InputTokens);
            row.OutputTokens = ended.Sum(t => t.OutputTokens);
            row.Score = result.Score;
            row.PassAll = result.PassAll;
            row.PassAny = result.PassAny;
            // The server learns only with a trial that the subject cannot use tools.
            if (row.Status == "notApplicable") return;
            bool skipped = ended.Count > 0 && ended.TrueForAll(t => t.Status == "notApplicable");
            row.Status = works ? "running" : skipped ? "notApplicable" : ReportStore.StatusOf(result);
        }

        private static string Fingerprint(RunCase row)
        {
            return String.Join('|', row.Status, row.Score, row.PassAll, row.PassAny, row.CompletedTrials, row.ErrorCount, row.DurationMs, row.InputTokens, row.OutputTokens);
        }

        private static TrialResult Result(Trial trial, IEnumerable<Check> checks)
        {
            TrialResult ret = new TrialResult
            {
                Trial = trial.TrialNumber, Score = trial.Score, DurationMs = trial.DurationMs, Requests = trial.Requests, Retries = trial.Retries,
                Status = trial.Status == "graded" ? TrialStatusEnum.Graded : trial.Status == "error" ? TrialStatusEnum.Error : trial.Status == "notApplicable" ? TrialStatusEnum.NotApplicable : TrialStatusEnum.NotRun
            };
            foreach (Check c in checks.OrderBy(c => c.Position))
                ret.Checks.Add(new CheckResult { Id = c.CheckKey, Required = c.Required, Judged = c.Judged, GradedBy = c.Grader, Confidence = c.Confidence, Answered = c.Answered, Status = c.Status == "passed" ? CheckStatusEnum.Passed : c.Status == "failed" ? CheckStatusEnum.Failed : CheckStatusEnum.NotGraded });
            // A trial that is stored without its checks still has their counts. Its score is the share that passed of those that were graded.
            if (ret.Checks.Count < 1 && trial.ChecksTotal > 0)
            {
                int graded = trial.ChecksPassed > 0 && trial.Score > 0 ? (int)Math.Clamp(Math.Round(trial.ChecksPassed / trial.Score), trial.ChecksPassed, trial.ChecksTotal) : trial.ChecksTotal;
                for (int i = 0; i < trial.ChecksTotal; i++) ret.Checks.Add(new CheckResult { Id = "check" + (i + 1), Required = true, Status = i < trial.ChecksPassed ? CheckStatusEnum.Passed : i < graded ? CheckStatusEnum.Failed : CheckStatusEnum.NotGraded });
            }
            return ret;
        }
    }
}
