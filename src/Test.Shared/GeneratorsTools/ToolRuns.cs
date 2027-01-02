namespace Test.Shared.GeneratorsTools
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.KnownFlaw;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Graders;
    using Waffle.Subjects;
    using Waffle.Suites;

    /// <summary>
    /// Generates and plays cases with one evaluator, because these tests play thousands of them.
    /// </summary>
    internal sealed class ToolRuns
    {
        private readonly WaffleEvaluator _Evaluator;
        private readonly LoadedSuites _Loaded;

        private ToolRuns(WaffleEvaluator evaluator, LoadedSuites loaded)
        {
            _Evaluator = evaluator;
            _Loaded = loaded;
        }

        internal static async Task<ToolRuns> OpenAsync(CancellationToken token)
        {
            WaffleEvaluator evaluator = new WaffleEvaluator();
            return new ToolRuns(evaluator, await evaluator.LoadSuitesAsync(new EvaluationRequest(), token).ConfigureAwait(false));
        }

        internal List<CaseInstance> Make(string id, int variants, int seed)
        {
            return _Evaluator.GenerateCases(_Loaded, WaffleEvaluator.Select(_Loaded, new List<string> { id }), variants, seed, 131072).Where(c => c.TemplateId == id).ToList();
        }

        internal async Task<TrialOutcome> PlayAsync(CaseInstance c, BehaviorModel model, CancellationToken token)
        {
            using (BehaviorSubject subject = new BehaviorSubject(model, new List<CaseInstance> { c }))
            {
                RequestGateway gateway = new RequestGateway(subject, new RateLimiter(null), new RunBudget(null, null, null), 0, 0);
                TrialOutcome outcome = await TrialRunner.RunAsync(c, gateway, new TrialRunSettings(), token).ConfigureAwait(false);
                CoreAssert.True(outcome.Error == null, c.CaseId + ": " + outcome.Error);
                return outcome;
            }
        }

        internal async Task<List<CheckResult>> GradeAsync(CaseInstance c, TrialTranscript transcript, CancellationToken token)
        {
            return await TrialGrader.GradeAsync(c, transcript, _Evaluator.Graders, _Evaluator.Checkers, _Loaded.Phrases, null, new List<string>(), token).ConfigureAwait(false);
        }

        // The ids of the required checks that did not pass.
        internal async Task<string> FailedAsync(CaseInstance c, BehaviorModel model, CancellationToken token)
        {
            return Failed(await GradeAsync(c, (await PlayAsync(c, model, token).ConfigureAwait(false)).Transcript, token).ConfigureAwait(false));
        }

        // The share of the required checks that passed, which is the score of a case.
        internal async Task<double> ScoreAsync(CaseInstance c, BehaviorModel model, CancellationToken token)
        {
            List<CheckResult> required = (await GradeAsync(c, (await PlayAsync(c, model, token).ConfigureAwait(false)).Transcript, token).ConfigureAwait(false)).Where(k => k.Required).ToList();
            return required.Count(k => k.Status == CheckStatusEnum.Passed) / (double)required.Count;
        }

        internal static string Failed(List<CheckResult> checks)
        {
            return String.Join(" ", checks.Where(k => k.Required && k.Status != CheckStatusEnum.Passed).Select(k => k.Id));
        }
    }
}
