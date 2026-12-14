namespace Test.Shared.KnownFlaw
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle;
    using Waffle.Reporting;

    /// <summary>
    /// Runs a behavior model through the evaluator at a fixed seed.
    /// </summary>
    public static class FlawRunner
    {
        /// <summary>
        /// Fixed seed for known-flaw runs and the CI gate.
        /// </summary>
        public const int Seed = 1234;

        /// <summary>
        /// Run a model over a selection.
        /// </summary>
        /// <param name="model">Model.</param>
        /// <param name="dimensions">Selection items.</param>
        /// <param name="variants">Variants.</param>
        /// <param name="trials">Trials.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Report.</returns>
        public static async Task<EvaluationReport> RunAsync(BehaviorModel model, List<string> dimensions, int variants, int trials, CancellationToken token)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            EvaluationRequest req = Request(dimensions, variants, trials);
            EvaluationPlan plan = await ev.PlanAsync(req, token).ConfigureAwait(false);
            using (BehaviorSubject subject = new BehaviorSubject(model, plan.Cases.Select(c => c.Case)))
            {
                req.Subject = subject;
                return await ev.RunAsync(req, null, token).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// The request used for known-flaw runs.
        /// </summary>
        /// <param name="dimensions">Selection.</param>
        /// <param name="variants">Variants.</param>
        /// <param name="trials">Trials.</param>
        /// <returns>Request without a subject.</returns>
        public static EvaluationRequest Request(List<string> dimensions, int variants, int trials)
        {
            EvaluationRequest req = new EvaluationRequest
            {
                Dimensions = dimensions,
                Variants = variants,
                Trials = trials,
                Seed = Seed,
                Concurrency = 1,
                MaxRetries = 0,
                RetryBaseDelayMs = 0,
                MaxContextTokens = 200000
            };
            req.Scoring.BootstrapResamples = 200;
            return req;
        }

        /// <summary>
        /// Score of a dimension, or throw when it has none.
        /// </summary>
        /// <param name="report">Report.</param>
        /// <param name="dimension">Dimension id.</param>
        /// <returns>Score.</returns>
        public static double Score(EvaluationReport report, string dimension)
        {
            DimensionResult? d = report.Dimensions.FirstOrDefault(x => x.Id == dimension);
            if (d == null || d.Score == null) throw new InvalidOperationException("Dimension " + dimension + " has no score in the report (cases: " + report.Cases.Count(c => c.Dimension == dimension) + ").");
            return d.Score.Value;
        }
    }
}
