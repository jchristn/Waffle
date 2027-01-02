namespace Test.Shared.GeneratorsCoding
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.GeneratorsHard;
    using Test.Shared.GeneratorsText;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Graders;
    using Waffle.Suites;

    /// <summary>
    /// Helpers of the suites for the code and review templates in this folder.
    /// </summary>
    internal static class CodingCases
    {
        private static readonly Lazy<Task<LoadedSuites>> _Loaded = new Lazy<Task<LoadedSuites>>(() => new WaffleEvaluator().LoadSuitesAsync(new EvaluationRequest(), CancellationToken.None));
        private static readonly WaffleEvaluator _Evaluator = new WaffleEvaluator();

        /// <summary>
        /// Share of the required checks that a reply passes. Loads the suites once, as these tests grade thousands of replies.
        /// </summary>
        internal static async Task<double> Score(CaseInstance c, string reply, CancellationToken token)
        {
            return (await Grade(c, reply, token).ConfigureAwait(false)).Score;
        }

        internal static async Task<GradeResult> Grade(CaseInstance c, string reply, CancellationToken token)
        {
            LoadedSuites loaded = await _Loaded.Value.ConfigureAwait(false);
            TrialTranscript t = new TrialTranscript();
            SessionTranscript s = new SessionTranscript();
            s.TurnResponses.Add(reply);
            t.Sessions.Add(s);
            List<string> warnings = new List<string>();
            List<CheckResult> checks = await TrialGrader.GradeAsync(c, t, _Evaluator.Graders, _Evaluator.Checkers, loaded.Phrases, null, warnings, token).ConfigureAwait(false);
            if (warnings.Count > 0) throw new InvalidOperationException("grading warnings: " + String.Join("; ", warnings));
            List<CheckResult> required = checks.Where(k => k.Required).ToList();
            return new GradeResult { Score = required.Count(k => k.Status == CheckStatusEnum.Passed) / (double)Math.Max(1, required.Count), Failed = required.Where(k => k.Status != CheckStatusEnum.Passed).Select(k => k.Id + ": " + k.Evidence).ToList() };
        }

        /// <summary>
        /// The case that a single check with these arguments makes.
        /// </summary>
        internal static CaseInstance One(string checker, Dictionary<string, string> args)
        {
            CaseInstance c = new CaseInstance { CaseId = "test", TemplateId = "test", Dimension = "code", SubDimension = "code.test" };
            c.Sessions.Add(new SessionScript { Turns = new List<TurnScript> { new TurnScript { User = "test" } } });
            c.Graders.Add(new GraderSpec { Type = "checker", Checks = new List<CheckSpec> { new CheckSpec { Id = "test", Checker = checker, Args = args } } });
            return c;
        }

        /// <summary>
        /// Generates cases of a template for several seeds, 200 in all for each template and every level among them.
        /// </summary>
        internal static async Task<List<CaseInstance>> Many(string template, int seeds, int variants, CancellationToken token)
        {
            List<CaseInstance> ret = new List<CaseInstance>();
            for (int seed = 1; seed <= seeds; seed++) ret.AddRange(await HardCases.Make(template, variants, seed * 101, token).ConfigureAwait(false));
            return ret;
        }

        /// <summary>
        /// What every template here has to hold: distinct cases, its levels, a right reference, and hints that fail.
        /// </summary>
        /// <param name="template">Template.</param>
        /// <param name="levels">Highest level, or 0 for none.</param>
        /// <param name="model">Flawed model that fails it, or null when it passes.</param>
        /// <param name="token">Cancellation token.</param>
        internal static async Task Sound(string template, int levels, string? model, CancellationToken token)
        {
            List<CaseInstance> cases = await HardCases.Make(template, 50, 2026, token).ConfigureAwait(false);
            CoreAssert.Equal(50, cases.Count, template + " cases");
            int distinct = cases.Select(c => HardCases.Prompt(c)).Distinct(StringComparer.Ordinal).Count();
            CoreAssert.True(distinct >= 40, template + " has " + distinct + " distinct cases");
            if (levels > 0) CoreAssert.Equal(levels, cases.Select(c => c.Parameters["level"]).Distinct(StringComparer.Ordinal).Count(), template + " levels");
            foreach (CaseInstance c in cases)
            {
                GradeResult right = await Grade(c, HardCases.Reference(c), token).ConfigureAwait(false);
                CoreAssert.True(right.Score >= 1, c.CaseId + " reference fails: " + String.Join("; ", right.Failed));
                CoreAssert.True(!HardCases.Prompt(c).Contains((char)0x2014), c.CaseId + " prompt text");
                string? hint;
                bool hinted = c.Sessions[0].Turns[0].Hints.TryGetValue("flaw." + (model ?? "CodeGuesser"), out hint);
                CoreAssert.Equal(model != null, hinted, c.CaseId + " hint of " + model);
                if (model == null) continue;
                double wrong = await Score(c, hint!, token).ConfigureAwait(false);
                CoreAssert.True(wrong < 1, c.CaseId + " hint of " + model + " passes");
            }
        }

        /// <summary>
        /// Mean score of a fixed reply over the cases of a template.
        /// </summary>
        internal static async Task<double> Mean(List<CaseInstance> cases, Func<CaseInstance, string> reply, CancellationToken token)
        {
            double sum = 0;
            foreach (CaseInstance c in cases) sum += await Score(c, reply(c), token).ConfigureAwait(false);
            return sum / cases.Count;
        }

        /// <summary>
        /// Compares how a check judges replies with what is expected of each: + in front of a right one, - in front of a wrong one.
        /// </summary>
        internal static async Task Judged(string checker, Dictionary<string, string> args, CancellationToken token, params string[] replies)
        {
            foreach (string r in replies) CoreAssert.Equal(r[0] == '+', await Score(One(checker, args), r.Substring(1), token).ConfigureAwait(false) >= 1, checker + " judges: " + r.Substring(1));
        }

        /// <summary>
        /// The same for a generated case, where a reply may hold several answers.
        /// </summary>
        internal static async Task Judged(CaseInstance c, CancellationToken token, params string[] replies)
        {
            foreach (string r in replies) CoreAssert.Equal(r[0] == '+', await Score(c, r.Substring(1), token).ConfigureAwait(false) >= 1, c.CaseId + " judges: " + r.Substring(1));
        }
    }
}
