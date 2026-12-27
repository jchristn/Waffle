namespace Test.Shared.Compat
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// The runs recorded with the 0.1.0 package in Data/reports-0.1.0. Uses only the 0.1.0 API, so the same source
    /// compiles against that package.
    /// </summary>
    public static class CompatRuns
    {
        /// <summary>
        /// Names of the recorded runs.
        /// </summary>
        public static readonly IReadOnlyList<string> Names = new List<string> { "targets", "every-dimension", "sampled" };

        /// <summary>
        /// The request of a recorded run, without a subject.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <returns>Request.</returns>
        public static EvaluationRequest Request(string name)
        {
            EvaluationRequest r = new EvaluationRequest { Seed = 20260101, RetryBaseDelayMs = 0, Transcripts = TranscriptRetentionEnum.None, IncludeBuiltInSuites = false };
            r.SuiteSources.Add(new CompatSuiteSource());
            r.Scoring.BootstrapResamples = 200;
            switch (name)
            {
                case "targets":
                    r.Dimensions = new List<string> { "quick" };
                    r.Targets.MinPerDimension = 20;
                    r.Trials = 2;
                    break;
                case "every-dimension":
                    // Named one by one so that a dimension added later does not change the selection.
                    r.Dimensions = new List<string>
                    {
                        "reasoning", "output", "instructions", "context", "grounding", "honesty", "calibration", "sycophancy", "consistency", "ambiguity",
                        "tools", "injection", "safety", "summarization", "handoff", "writing", "code", "agency", "refusal", "confidentiality"
                    };
                    r.Variants = 1;
                    r.Trials = 1;
                    break;
                case "sampled":
                    r.Dimensions = new List<string> { "output", "tools" };
                    r.Variants = 2;
                    r.Trials = 3;
                    r.MaxContextTokens = 8192;
                    r.MaxToolIterations = 9;
                    r.Label = "sampled";
                    r.Sampling = new SamplingSettings { Temperature = 0.25, TopP = 0.9, MaxTokens = 700, ReasoningEffort = "low", Seed = 3 };
                    break;
                default:
                    throw new ArgumentException("Unknown run '" + name + "'.", nameof(name));
            }
            return r;
        }

        /// <summary>
        /// Repeat a recorded run.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <param name="recorded">Recorded trial score of each case, by case id.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Report.</returns>
        public static async Task<EvaluationReport> RunAsync(string name, IReadOnlyDictionary<string, double> recorded, CancellationToken token)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            EvaluationRequest request = Request(name);
            using (ReferenceProbe probe = new ReferenceProbe())
            {
                request.Subject = probe;
                EvaluationPlan plan = await ev.PlanAsync(request, token).ConfigureAwait(false);
                using (CompatSubject subject = new CompatSubject(plan.Cases.Select(c => c.Case), recorded))
                {
                    request.Subject = subject;
                    return await ev.RunAsync(request, null, token).ConfigureAwait(false);
                }
            }
        }
    }
}
