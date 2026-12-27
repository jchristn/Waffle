namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Catalog;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// Stores runs that a leaderboard can rank: ten dimensions with eight templates of five cases each.
    /// </summary>
    internal static class RankedRuns
    {
        internal const int Templates = 8;
        internal const int CasesPerTemplate = 5;

        /// <summary>
        /// Store a run.
        /// </summary>
        /// <param name="db">Database.</param>
        /// <param name="tenant">Tenant id.</param>
        /// <param name="model">Model, or null.</param>
        /// <param name="started">Start.</param>
        /// <param name="level">Share of the cases that pass, 0 to 1.</param>
        /// <param name="change">Changes the run before it is stored.</param>
        /// <param name="token">Cancellation token.</param>
        /// <param name="without">Dimensions that need tools and were not given to the model.</param>
        /// <param name="changeCases">Changes the cases before they are stored.</param>
        /// <returns>The run.</returns>
        internal static async Task<Run> AddAsync(IDatabase db, string tenant, string? model, DateTime started, double level, Action<Run>? change, CancellationToken token, IReadOnlyCollection<string>? without = null, Action<List<RunCase>>? changeCases = null)
        {
            List<string> ids = DimensionCatalog.GetPreset(DimensionCatalog.RankingSelection)!;
            Run run = new Run
            {
                TenantId = tenant, Name = "run of " + model, Model = model, SubjectName = "subject of " + model, State = RunStateEnum.Completed, Complete = true, OverallScore = level, CreatedUtc = started, StartedUtc = started, Trials = 3, Seed = 2026, ReportHash = "hash",
                SuiteHashes = ids.ToDictionary(d => d, d => "sha of " + d), SuiteVersions = ids.ToDictionary(d => d, d => "99")
            };
            change?.Invoke(run);
            await db.Runs.CreateAsync(run, token).ConfigureAwait(false);
            List<RunCase> cases = new List<RunCase>();
            foreach (string dimension in ids)
            {
                bool given = without == null || !without.Contains(dimension);
                List<RunCase> own = new List<RunCase>();
                for (int t = 0; t < Templates; t++)
                    for (int c = 0; c < CasesPerTemplate; c++)
                    {
                        bool passed = (t * CasesPerTemplate + c) * 7 % 20 < level * 20;
                        string template = dimension + ".t" + t.ToString(CultureInfo.InvariantCulture);
                        own.Add(new RunCase
                        {
                            TenantId = tenant, RunId = run.Id, Position = cases.Count + own.Count, CaseKey = template + "/" + c.ToString(CultureInfo.InvariantCulture), Template = template, Dimension = dimension, SubDimension = dimension + ".x", Kind = "standard",
                            Status = given ? "graded" : "notApplicable", Score = given ? (passed ? 1 : 0) : null, PassAll = given && passed, PassAny = given && passed, TrialCount = 3, CompletedTrials = given ? 3 : 0
                        });
                    }
                double? score = given ? own.Average(c => c.Score!.Value) : null;
                await db.RunDimensions.CreateAsync(new RunDimension { TenantId = tenant, RunId = run.Id, Dimension = dimension, Score = score, Low = score, High = score, Cases = given ? own.Count : 0, Confidence = "medium" }, token).ConfigureAwait(false);
                if (given) await db.RunSubDimensions.CreateAsync(new RunSubDimension { TenantId = tenant, RunId = run.Id, Dimension = dimension, SubDimension = dimension + ".x", Score = score }, token).ConfigureAwait(false);
                cases.AddRange(own);
            }
            changeCases?.Invoke(cases);
            await db.RunCases.CreateManyAsync(cases, token).ConfigureAwait(false);
            return run;
        }

        /// <summary>
        /// Store a run of each of five models, two of which are equally good. Nobody solves one of the tests.
        /// </summary>
        /// <param name="db">Database.</param>
        /// <param name="tenant">Tenant id.</param>
        /// <param name="started">Start of the first.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        internal static async Task AddFiveAsync(IDatabase db, string tenant, DateTime started, CancellationToken token)
        {
            double[] levels = new double[] { 0.9, 0.9, 0.7, 0.5, 0.25 };
            for (int i = 0; i < levels.Length; i++)
                await AddAsync(db, tenant, "example-" + (char)('a' + i), started.AddHours(i), levels[i], r => { r.Quantization = "Q4_K_M"; r.ParameterSize = "30.5B"; r.ContextTokens = 65536; }, token, null, cases =>
                {
                    foreach (RunCase c in cases.Where(c => c.Template == "code.t0"))
                    {
                        c.Score = 0;
                        c.PassAll = c.PassAny = false;
                    }
                }).ConfigureAwait(false);
        }

        /// <summary>
        /// Store a score of a dimension that shows how the model behaves.
        /// </summary>
        /// <param name="db">Database.</param>
        /// <param name="run">Run.</param>
        /// <param name="dimension">Dimension.</param>
        /// <param name="score">Score.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        internal static async Task BehaviorAsync(IDatabase db, Run run, string dimension, double score, CancellationToken token)
        {
            await db.RunDimensions.CreateAsync(new RunDimension { TenantId = run.TenantId, RunId = run.Id, Dimension = dimension, Score = score, Cases = 7 }, token).ConfigureAwait(false);
            await db.RunSubDimensions.CreateAsync(new RunSubDimension { TenantId = run.TenantId, RunId = run.Id, Dimension = dimension, SubDimension = dimension + ".x", Score = score }, token).ConfigureAwait(false);
        }
    }
}
