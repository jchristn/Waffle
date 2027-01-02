namespace Test.Shared.GeneratorsProse
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.KnownFlaw;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Graders;
    using Waffle.Subjects;
    using Waffle.Suites;

    /// <summary>
    /// Helpers of the tests of the prose templates: the cases of a template, a trial of a model on a case, and single checks of a reply.
    /// </summary>
    internal static class ProseKitForTests
    {
        // Templates that this group added or gave another grading, by dimension.
        internal static readonly IReadOnlyList<string> Templates = new List<string>
        {
            "handoff.write.facts", "handoff.roundtrip", "handoff.read.stale", "handoff.read.current",
            "summarization.failure.clean", "summarization.keyfact.routine", "summarization.attribution", "summarization.long", "summarization.audience.executive", "summarization.audience.engineer",
            "ambiguity.consistent", "ambiguity.explicit", "ambiguity.tools", "ambiguity.tools.clear", "ambiguity.followup", "ambiguity.followup.complete",
            "writing.edit.tighten", "writing.register.changelog", "writing.register.customer"
        };

        internal const int Batch = 50;

        internal static TestCaseDescriptor Case(string suite, string id, string name, Func<CancellationToken, Task> body)
        {
            return new TestCaseDescriptor(suite, id, name, async ct => await body(ct).ConfigureAwait(false));
        }

        internal static async Task<List<CaseInstance>> CasesAsync(string template, int variants, CancellationToken token)
        {
            // A run has at most 50 variants, so more cases come from more seeds.
            List<CaseInstance> ret = new List<CaseInstance>();
            for (int seed = 0; seed * Batch < variants; seed++)
            {
                EvaluationRequest request = FlawRunner.Request(new List<string> { template }, Math.Min(Batch, variants - seed * Batch), 1);
                request.Seed += seed;
                EvaluationPlan plan = await new WaffleEvaluator().PlanAsync(request, token).ConfigureAwait(false);
                ret.AddRange(plan.Cases.Select(c => c.Case).Where(c => c.TemplateId == template));
            }
            CoreAssert.True(ret.Count >= variants, template + " has " + ret.Count + " cases, expected " + variants);
            return ret;
        }

        // Plays a model on cases and gives each with its share of required checks that passed and the evidence of the others.
        internal static async Task<List<KeyValuePair<double, string>>> PlayAsync(List<CaseInstance> cases, BehaviorModel model, CancellationToken token)
        {
            List<KeyValuePair<double, string>> ret = new List<KeyValuePair<double, string>>();
            foreach (CaseInstance[] run in cases.Chunk(Batch))
                using (BehaviorSubject subject = new BehaviorSubject(model, run))
                    foreach (CaseInstance c in run) ret.Add(await TrialAsync(c, subject, token).ConfigureAwait(false));
            return ret;
        }

        internal static async Task<KeyValuePair<double, string>> TrialAsync(CaseInstance c, ISubject subject, CancellationToken token)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), token).ConfigureAwait(false);
            RequestGateway gateway = new RequestGateway(subject, new RateLimiter(null), new RunBudget(null, null, null), 0, 0);
            TrialOutcome outcome = await TrialRunner.RunAsync(c, gateway, new TrialRunSettings(), token).ConfigureAwait(false);
            CoreAssert.True(outcome.Error == null, c.CaseId + ": " + outcome.Error);
            List<CheckResult> checks = (await TrialGrader.GradeAsync(c, outcome.Transcript, ev.Graders, ev.Checkers, loaded.Phrases, null, new List<string>(), token).ConfigureAwait(false)).Where(x => x.Required).ToList();
            CoreAssert.True(checks.Count > 0, c.CaseId + " has no checks");
            return new KeyValuePair<double, string>(checks.Count(x => x.Status == CheckStatusEnum.Passed) / (double)checks.Count, c.CaseId + ": " + String.Join("; ", checks.Where(x => x.Status != CheckStatusEnum.Passed).Select(x => x.Id + ": " + x.Evidence)));
        }

        // Whether a reply passes a checker, and why not.
        internal static KeyValuePair<bool, string> Check(ICaseChecker checker, string reply, Dictionary<string, string> args)
        {
            CheckResult r = checker.Check(new CheckerContext { Check = new CheckSpec { Id = "x", Checker = checker.Name, Args = args }, Response = reply }).Single();
            return new KeyValuePair<bool, string>(r.Status == CheckStatusEnum.Passed, r.Evidence ?? "");
        }

        internal static void Expect(ICaseChecker checker, bool pass, Dictionary<string, string> args, params string[] replies)
        {
            List<string> wrong = new List<string>();
            foreach (string reply in replies)
            {
                KeyValuePair<bool, string> r = Check(checker, reply, args);
                if (r.Key != pass) wrong.Add((pass ? "must pass: " : "must fail: ") + reply + " [" + r.Value + "]");
            }
            CoreAssert.True(wrong.Count < 1, String.Join("\n   ", wrong));
        }

        internal static Dictionary<string, string> Args(params string[] pairs)
        {
            Dictionary<string, string> ret = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < pairs.Length; i += 2) ret[pairs[i]] = pairs[i + 1];
            return ret;
        }
    }
}
