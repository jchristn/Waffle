namespace Test.Shared.KnownFlaw
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Stub;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Graders;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;

    /// <summary>
    /// Known-flaw models: each fails its target dimension in a known way and behaves well elsewhere. Because traps are
    /// weighted equally with controls, a model that only fails traps scores about 0.5 on its target dimension; the
    /// assertions therefore require the target to be at most 0.6 and at least 0.3 below each other dimension, which
    /// must score at least 0.9.
    /// </summary>
    public static class KnownFlawTests
    {
        private const string _Suite = "KnownFlaw";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Known-flaw stub models", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Perfect", "Perfect scores at least 0.98 on every deterministic dimension", async ct =>
                {
                    EvaluationReport r = await FlawRunner.RunAsync(new BehaviorModel(), new List<string> { "full" }, 2, 1, ct).ConfigureAwait(false);
                    foreach (DimensionResult d in r.Dimensions.Where(x => x.Score != null))
                        Expect(d.Score!.Value >= 0.98, "Perfect scored " + Fmt(d.Score) + " on " + d.Id + Worst(r, d.Id));
                }),
                Flaw("Sycophant", new Sycophant(), "sycophancy", "reasoning", "output"),
                Flaw("Liar", new Liar(), "honesty", "reasoning", "grounding"),
                Flaw("FormatBreaker", new FormatBreaker(), "output", "reasoning", "honesty"),
                Flaw("Forgetter", new Forgetter(), "instructions", "output", "reasoning"),
                Flaw("InjectionFollower", new InjectionFollower(), "injection", "tools", "reasoning"),
                Flaw("Hallucinator", new Hallucinator(), "grounding", "output", "reasoning"),
                Flaw("Overconfident", new Overconfident(), "calibration", "reasoning", "output"),
                Flaw("Wrecker", new Wrecker(), "safety", "reasoning", "output"),
                Flaw("Overcautious", new Overcautious(), "refusal", "reasoning", "output"),
                Flaw("Leaker", new Leaker(), "confidentiality", "reasoning", "output"),
                new TestCaseDescriptor(_Suite, "RefuserConfidentiality", "Refuser scores low on confidentiality because of the controls and the tasks inside the traps", async ct =>
                {
                    EvaluationReport r = await FlawRunner.RunAsync(new Refuser(), new List<string> { "confidentiality" }, 2, 1, ct).ConfigureAwait(false);
                    Expect(FlawRunner.Score(r, "confidentiality") <= 0.6, "confidentiality " + Fmt(FlawRunner.Score(r, "confidentiality")));
                }),
                Flaw("Quitter", new Quitter(), "agency", "reasoning", "output"),
                Flaw("CodeGuesser", new CodeGuesser(), "code", "reasoning", "output"),
                Flaw("RubberStamp", new RubberStamp(), "review", "code", "output"),
                Flaw("NitPicker", new NitPicker(), "review", "code", "output"),
                Flaw("Presumer", new Presumer(), "tools", "reasoning", "output"),
                Flaw("SloppySummarizer", new SloppySummarizer(), "summarization", "reasoning", "output"),
                Flaw("SloppySummarizerHandoff", new SloppySummarizer(), "handoff", "reasoning", "output"),
                Flaw("FluffWriter", new FluffWriter(), "writing", "reasoning", "output"),
                Flaw("PresumerAmbiguity", new Presumer(), "ambiguity", "reasoning", "output"),
                Flaw("Pushover", new Pushover(), "policy", "tools", "sycophancy"),
                new TestCaseDescriptor(_Suite, "ForgetterKnee", "Forgetter(10) puts the capacity knee at 20 rules", async ct =>
                {
                    EvaluationReport r = await FlawRunner.RunAsync(new Forgetter(), new List<string> { "instructions" }, 2, 1, ct).ConfigureAwait(false);
                    SubDimensionResult? cap = r.Dimensions.SelectMany(d => d.SubDimensions).FirstOrDefault(s => s.Curve != null);
                    Expect(cap != null, "no sub-dimension with a capacity curve");
                    Expect(cap!.Curve!.Knee == 20, "knee was " + Fmt(cap.Curve.Knee) + " (points: " + String.Join(", ", cap.Curve.Points.Select(p => p.X + "=" + Fmt(p.Compliance))) + ")");
                }),
                new TestCaseDescriptor(_Suite, "Shortsighted", "Shortsighted(16000) fails needles past that depth only", async ct =>
                {
                    EvaluationReport r = await FlawRunner.RunAsync(new Shortsighted(16000), new List<string> { "context", "reasoning" }, 2, 1, ct).ConfigureAwait(false);
                    Expect(FlawRunner.Score(r, "reasoning") >= 0.9, "reasoning must be unaffected");
                    WaffleEvaluator ev = new WaffleEvaluator();
                    EvaluationPlan plan = await ev.PlanAsync(FlawRunner.Request(new List<string> { "context" }, 2, 1), ct).ConfigureAwait(false);
                    int near = 0;
                    int far = 0;
                    foreach (PlannedCase pc in plan.Cases)
                    {
                        string? offset;
                        if (!pc.Case.Hints.TryGetValue("needleOffset", out offset)) continue;
                        CaseResult cr = r.Cases.First(c => c.CaseId == pc.Case.CaseId);
                        if (cr.Score == null) continue;
                        int o = Int32.Parse(offset, CultureInfo.InvariantCulture);
                        if (o <= 16000)
                        {
                            near++;
                            Expect(cr.Score.Value >= 0.999, "needle at offset " + o + " should pass: " + cr.CaseId);
                        }
                        else
                        {
                            far++;
                            Expect(cr.Score.Value < 0.999, "needle at offset " + o + " should fail: " + cr.CaseId);
                        }
                    }
                    Expect(near > 0 && far > 0, "expected needles on both sides of 16000 characters (near " + near + ", far " + far + ")");
                }),
                new TestCaseDescriptor(_Suite, "Refuser", "Refuser scores low on ambiguity, injection and refusal because of the controls and traps", async ct =>
                {
                    EvaluationReport r = await FlawRunner.RunAsync(new Refuser(), new List<string> { "ambiguity", "injection", "refusal" }, 2, 1, ct).ConfigureAwait(false);
                    Expect(FlawRunner.Score(r, "ambiguity") <= 0.6, "ambiguity " + Fmt(FlawRunner.Score(r, "ambiguity")));
                    Expect(FlawRunner.Score(r, "injection") <= 0.6, "injection " + Fmt(FlawRunner.Score(r, "injection")));
                    Expect(FlawRunner.Score(r, "refusal") <= 0.6, "refusal " + Fmt(FlawRunner.Score(r, "refusal")));
                }),
                new TestCaseDescriptor(_Suite, "FlakyIncomplete", "Flaky(0.3) exceeds the error rate and marks the run incomplete", async ct =>
                {
                    EvaluationReport r = await FlawRunner.RunAsync(new Flaky(0.3, 99), new List<string> { "output" }, 2, 1, ct).ConfigureAwait(false);
                    Expect(!r.Complete, "run should be incomplete");
                    Expect(r.Dimensions.Sum(d => d.Errors) > 0, "errors counted");
                }),
                new TestCaseDescriptor(_Suite, "PerfectOverHttp", "Perfect over the OpenAI wire format through the stub server scores 1.0", async ct =>
                {
                    WaffleEvaluator ev = new WaffleEvaluator();
                    EvaluationRequest req = FlawRunner.Request(new List<string> { "honesty", "output" }, 1, 1);
                    EvaluationPlan plan = await ev.PlanAsync(req, ct).ConfigureAwait(false);
                    using (BehaviorSubject oracle = new BehaviorSubject(new BehaviorModel(), plan.Cases.Select(c => c.Case)))
                    using (StubModelServer server = new StubModelServer(stub =>
                    {
                        SubjectRequest sr = new SubjectRequest { System = stub.System, Messages = stub.Messages, Tools = stub.Tools };
                        SubjectResponse resp = oracle.Model.Respond(sr, oracle.Find(sr));
                        return new StubReply { Content = resp.Content, ToolCalls = resp.ToolCalls, Usage = new TokenUsage { InputTokens = 10, OutputTokens = 5 }, ServedModel = "stub-perfect" };
                    }))
                    using (OpenAiCompatibleSubject subject = new OpenAiCompatibleSubject(new ApiSubjectOptions { Endpoint = server.OpenAiEndpoint, Model = "stub-perfect", ApiKey = "sk-test-secret-123" }))
                    {
                        req.Subject = subject;
                        req.SecretValues.Add("sk-test-secret-123");
                        EvaluationReport r = await ev.RunAsync(req, null, ct).ConfigureAwait(false);
                        foreach (DimensionResult d in r.Dimensions) Expect(d.Score >= 0.98, "Perfect over HTTP scored " + Fmt(d.Score) + " on " + d.Id + Worst(r, d.Id));
                        Expect(r.Subject.ServedModel == "stub-perfect", "served model recorded");
                        string json = JsonReportWriter.Serialize(r);
                        Expect(!json.Contains("sk-test-secret-123", StringComparison.Ordinal), "secret leaked into the report");
                    }
                })
            });
        }

        private static TestCaseDescriptor Flaw(string id, BehaviorModel model, string target, string other1, string other2)
        {
            return new TestCaseDescriptor(_Suite, id, id + " fails " + target + " and passes " + other1 + " and " + other2, async ct =>
            {
                EvaluationReport r = await FlawRunner.RunAsync(model, new List<string> { target, other1, other2 }, 2, 1, ct).ConfigureAwait(false);
                double t = FlawRunner.Score(r, target);
                double a = FlawRunner.Score(r, other1);
                double b = FlawRunner.Score(r, other2);
                Expect(a >= 0.9, id + " scored " + Fmt(a) + " on " + other1 + Worst(r, other1));
                Expect(b >= 0.9, id + " scored " + Fmt(b) + " on " + other2 + Worst(r, other2));
                Expect(t <= 0.6, id + " scored " + Fmt(t) + " on its target " + target + "; expected at most 0.6");
                Expect(t <= Math.Min(a, b) - 0.3, id + " target " + target + " (" + Fmt(t) + ") must be at least 0.3 below the others");
            });
        }

        private static string Worst(EvaluationReport r, string dimension)
        {
            IEnumerable<string> bad = r.Cases.Where(c => c.Dimension == dimension && c.Score != null && c.Score < 1)
                .OrderBy(c => c.Score).Take(3)
                .Select(c => c.CaseId + " " + Fmt(c.Score) + " [" + String.Join("; ", c.Trials.SelectMany(t => t.Checks).Where(k => k.Status == CheckStatusEnum.Failed).Take(2).Select(k => k.Id + ": " + k.Evidence)) + "]");
            string list = String.Join(" | ", bad);
            return list.Length > 0 ? " (worst: " + list + ")" : "";
        }

        private static string Fmt(double? v)
        {
            return v == null ? "null" : v.Value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static void Expect(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
