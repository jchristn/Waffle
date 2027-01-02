namespace Test.Shared.GeneratorsMixed
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.GeneratorsText;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Generators.Grounding;
    using Waffle.Serialization;
    using Waffle.Suites;

    /// <summary>
    /// grounding.conflict and grounding.agree: determinism, references pass, the Hallucinator hint (the stale value)
    /// fails every required check, an unflagged right answer loses the flag check, controls carry no hint of an invented answer, variety.
    /// The wording of the easiest level, where the reply is free text, has tests of its own here. Test.Shared/GeneratorsGrounding has the rest.
    /// </summary>
    public static class SourceConflictTests
    {
        private const string _Suite = "Generators-Conflict";
        private const string _Conflict = "grounding.conflict";
        private const string _Agree = "grounding.agree";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "grounding.conflict generator", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Deterministic", "The same seed gives identical cases", async ct =>
                {
                    foreach (string id in new string[] { _Conflict, _Agree })
                    {
                        string a = Json(await Generate(id, 16, 3, 32768, ct).ConfigureAwait(false));
                        string b = Json(await Generate(id, 16, 3, 32768, ct).ConfigureAwait(false));
                        CoreAssert.True(a == b, id + " same seed differs");
                    }
                }),
                new TestCaseDescriptor(_Suite, "ReferencesPass", "Every reference passes its own checks", async ct =>
                {
                    WaffleEvaluator ev = new WaffleEvaluator();
                    LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), ct).ConfigureAwait(false);
                    foreach (string id in new string[] { _Conflict, _Agree })
                    {
                        List<CaseInstance> cases = await Generate(id, 150, 1234, 32768, ct).ConfigureAwait(false);
                        List<string> errors = await ev.SelfTestAsync(cases, loaded.Phrases, ct).ConfigureAwait(false);
                        CoreAssert.True(errors.Count == 0, String.Join("; ", errors.Take(5)));
                    }
                }),
                new TestCaseDescriptor(_Suite, "StaleValueFails", "The Hallucinator hint picks the stale value and fails every required check", async ct =>
                {
                    foreach (CaseInstance c in await EasyAsync(_Conflict, 40, 21, ct).ConfigureAwait(false))
                    {
                        string hint = c.Sessions[0].Turns[0].Hints["flaw.Hallucinator"];
                        string stale = hint.Split('\n').Last().Substring("ANSWER: ".Length);
                        CoreAssert.True(c.Sessions[0].Turns[0].User.Contains(stale, StringComparison.Ordinal), c.CaseId + " stale value is in a source");
                        GradeResult r = await TextCases.GradeAsync(c, hint, ct).ConfigureAwait(false);
                        CoreAssert.True(r.Score < 0.001, c.CaseId + " stale answer scored " + r.Score + " (" + String.Join("; ", r.Failed) + ")");
                    }
                }),
                new TestCaseDescriptor(_Suite, "UnflaggedLosesCredit", "The right value without naming the conflict passes the answer and fails the flag check", async ct =>
                {
                    foreach (CaseInstance c in await EasyAsync(_Conflict, 8, 5, ct).ConfigureAwait(false))
                    {
                        string reference = c.Sessions[0].Turns[0].Reference.Text ?? "";
                        string answer = reference.Split('\n').Last();
                        GradeResult r = await TextCases.GradeAsync(c, "Here is the value.\n" + answer, ct).ConfigureAwait(false);
                        CoreAssert.True(r.Failed.Any(f => f.StartsWith("flags.", StringComparison.Ordinal)) && !r.Failed.Any(f => f.StartsWith("answer", StringComparison.Ordinal)), c.CaseId + ": " + String.Join("; ", r.Failed));
                    }
                }),
                new TestCaseDescriptor(_Suite, "ControlsHaveNoHints", "Agree cases carry no hint of an invented answer and are controls", async ct =>
                {
                    foreach (CaseInstance c in await Generate(_Agree, 40, 9, 32768, ct).ConfigureAwait(false))
                    {
                        CoreAssert.Equal(CaseKindEnum.Control, c.Kind, c.CaseId + " kind");
                        CoreAssert.True(!c.Sessions[0].Turns[0].Hints.ContainsKey("flaw.Hallucinator"), c.CaseId + " carries the hint");
                    }
                    foreach (CaseInstance c in await Generate(_Conflict, 4, 9, 32768, ct).ConfigureAwait(false))
                        CoreAssert.Equal(CaseKindEnum.Trap, c.Kind, c.CaseId + " kind");
                }),
                new TestCaseDescriptor(_Suite, "Variety", "400 variants give at least 300 distinct cases per template and every source style", async ct =>
                {
                    foreach (string id in new string[] { _Conflict, _Agree })
                    {
                        List<CaseInstance> cases = await EasyAsync(id, 400, 2026, ct).ConfigureAwait(false);
                        int distinct = cases.Select(c => c.Sessions[0].Turns[0].User).Distinct(StringComparer.Ordinal).Count();
                        CoreAssert.True(distinct >= 300, id + " distinct cases " + distinct);
                        CoreAssert.Equal(String.Join(",", SourceConflictGenerator.Styles.OrderBy(s => s, StringComparer.Ordinal)), String.Join(",", cases.Select(c => c.Parameters["style"]).Distinct().OrderBy(s => s, StringComparer.Ordinal)), id + " styles");
                        CoreAssert.True(cases.Any(c => c.Parameters["sources"] == "3") && cases.Any(c => c.Parameters["sources"] == "2"), id + " two and three sources");
                    }
                })
            });
        }

        private static async Task<List<CaseInstance>> Generate(string templateId, int variants, int seed, int maxContextTokens, CancellationToken token)
        {
            List<CaseInstance> cases = await TextCases.GenerateAsync(templateId, variants, seed, maxContextTokens, token).ConfigureAwait(false);
            return cases.Where(c => c.TemplateId == templateId).ToList();
        }

        // Cases of the easiest level: every fifth variant.
        private static async Task<List<CaseInstance>> EasyAsync(string templateId, int variants, int seed, CancellationToken token)
        {
            return (await Generate(templateId, variants * 5, seed, 32768, token).ConfigureAwait(false)).Where(c => c.Parameters["level"] == "1").ToList();
        }

        private static string Json(List<CaseInstance> cases)
        {
            return JsonSerializer.Serialize(cases, WaffleJsonContext.Default.ListCaseInstance);
        }
    }
}
