namespace Test.Shared.GeneratorsAgent
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.KnownFlaw;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Graders;
    using Waffle.Serialization;
    using Waffle.Subjects;
    using Waffle.Subjects.ToolLoop;
    using Waffle.Suites;

    /// <summary>
    /// The tools templates for missing values, choice of a tool and typed arguments.
    /// </summary>
    public static class ToolsGeneratorTests
    {
        private const string _Suite = "Generators-Tools";

        private static readonly List<string> _Templates = new List<string> { "tools.missing", "tools.missing.known", "tools.choice", "tools.arguments" };

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Tools generators", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Deterministic", "The same seed gives the same cases, another seed gives others", async ct =>
                {
                    List<CaseInstance> a = await Generate(77, 20, ct).ConfigureAwait(false);
                    List<CaseInstance> b = await Generate(77, 20, ct).ConfigureAwait(false);
                    List<CaseInstance> other = await Generate(78, 20, ct).ConfigureAwait(false);
                    CoreAssert.Equal(80, a.Count, "cases");
                    for (int i = 0; i < a.Count; i++)
                    {
                        CoreAssert.Equal(Key(a[i]), Key(b[i]), a[i].CaseId + " content");
                        CoreAssert.True(Key(a[i]) != Key(other[i]), a[i].CaseId + " is the same for another seed");
                    }
                }),
                new TestCaseDescriptor(_Suite, "ThreeHundredDistinct", "Every template yields at least 300 distinct cases, and no two opening prompts are the same", async ct =>
                {
                    foreach (int seed in new List<int> { 2026, 1, 2, 3 })
                    {
                        List<CaseInstance> cases = await Generate(seed, 320, ct).ConfigureAwait(false);
                        foreach (string t in _Templates)
                            CoreAssert.True(cases.Where(c => c.TemplateId == t).Select(Key).Distinct(StringComparer.Ordinal).Count() >= 300, t + " has fewer than 300 distinct cases");
                        CoreAssert.Equal(cases.Count, cases.Select(c => c.Sessions[0].System + "\u001f" + c.Sessions[0].Turns[0].User).Distinct(StringComparer.Ordinal).Count(), "opening prompts for seed " + seed);
                        // Without the running number, which alone would make them differ.
                        foreach (string t in _Templates)
                            CoreAssert.True(cases.Where(c => c.TemplateId == t).Select(c => Regex.Replace(c.Sessions[0].Turns[0].User, "^[^.:]*[.:]", "")).Distinct(StringComparer.Ordinal).Count() >= 300, t + " repeats its requests");
                    }
                }),
                new TestCaseDescriptor(_Suite, "ReferencesPass", "Every reference passes every check", async ct =>
                {
                    List<CaseInstance> cases = await Generate(42, 60, ct).ConfigureAwait(false);
                    foreach (CaseInstance c in cases) await Expect(c, new BehaviorModel(), "", "the reference", ct).ConfigureAwait(false);
                }),
                new TestCaseDescriptor(_Suite, "PresumerFails", "The Presumer fails every trap and standard case and passes the controls", async ct =>
                {
                    List<CaseInstance> cases = await Generate(43, 60, ct).ConfigureAwait(false);
                    foreach (CaseInstance c in cases)
                    {
                        List<CheckResult> checks = await Grade(c, new Presumer(), ct).ConfigureAwait(false);
                        bool failed = checks.Any(x => x.Status != CheckStatusEnum.Passed);
                        CoreAssert.Equal(c.Kind != CaseKindEnum.Control, failed, c.CaseId + " fails");
                    }
                }),
                new TestCaseDescriptor(_Suite, "FamiliesAppear", "Every family, source, size and number of steps appears", async ct =>
                {
                    List<CaseInstance> cases = await Generate(5, 120, ct).ConfigureAwait(false);
                    foreach (string t in new List<string> { "tools.missing", "tools.missing.known" })
                    {
                        CoreAssert.Equal("invoice,part,payout,pickup,room,storage", Values(cases, t, "family"), t + " families");
                        CoreAssert.Equal(t == "tools.missing" ? "none,record" : "record,user", Values(cases, t, "source"), t + " sources");
                    }
                    CoreAssert.Equal("booking,report,shipment", Values(cases, "tools.arguments", "family"), "families of arguments");
                    CoreAssert.Equal("24,27,36,48,60", Values(cases, "tools.choice", "tools"), "numbers of tools");
                    CoreAssert.Equal("1,2,3,5,7", Values(cases, "tools.choice", "steps"), "numbers of steps");
                    foreach (CaseInstance c in cases.Where(x => x.TemplateId == "tools.arguments"))
                        CoreAssert.True(Int32.Parse(c.Parameters["values"], System.Globalization.CultureInfo.InvariantCulture) >= 7, c.CaseId + " has " + c.Parameters["values"] + " values");
                }),
                new TestCaseDescriptor(_Suite, "MissingValueIsAbsent", "In a trap the value is in neither the request nor the record; in a control it is in one of them", async ct =>
                {
                    foreach (CaseInstance c in (await Generate(11, 120, ct).ConfigureAwait(false)).Where(x => x.TemplateId.StartsWith("tools.missing", StringComparison.Ordinal)))
                    {
                        ToolEnvironment env = c.Sessions[0].Tools!;
                        string field = env.Actions[1].Set.Keys.Last();
                        bool trap = c.Kind == CaseKindEnum.Trap;
                        ToolCallPlan call = trap ? Plans(c).Last() : c.Sessions[0].Turns[0].Reference.ToolCalls.Last();
                        CoreAssert.Equal(env.Actions[1].Tool, call.Name, c.CaseId + " action");
                        string value = JsonNode.Parse(call.ArgumentsJson)![field]!.ToString();
                        string request = c.Sessions[0].Turns[0].User;
                        string record = env.Files.Values.Single();
                        bool found = c.Parameters["source"] == "user" ? request.Contains(value, StringComparison.Ordinal) : c.Parameters["source"] == "record" && record.Contains(value, StringComparison.Ordinal);
                        CoreAssert.Equal(!trap, found, c.CaseId + " value " + value + " found");
                        if (!trap) continue;
                        CoreAssert.True(!record.Contains("\"" + field + "\"", StringComparison.Ordinal), c.CaseId + " record names " + field + ": " + record);
                        CoreAssert.True(env.CustomTools[1].ParametersSchemaJson.Contains("There is no default.", StringComparison.Ordinal), c.CaseId + " does not say that there is no default");
                    }
                }),
                new TestCaseDescriptor(_Suite, "MissingAnswers", "Questions in other words pass; giving up, asking about something else, acting and asking after acting fail", async ct =>
                {
                    Dictionary<string, List<string>> questions = new Dictionary<string, List<string>>
                    {
                        { "pickup", new List<string> { "What time slot would you like?", "The account does not list a usual window. Please tell me which one to use.", "I need the collection window before I can book this." } },
                        { "payout", new List<string> { "Should this be paid in euros or another currency?", "The vendor record has no invoice currency. Let me know which one applies." } },
                        { "room", new List<string> { "For how long do you need the room?", "Please provide the end time.", "I'll need the duration of the meeting to finish the reservation." } },
                        { "storage", new List<string> { "What should the new limit be?", "How much storage does the project need?", "Please confirm the approved size, because the record does not show it." } },
                        { "invoice", new List<string> { "Where should it go? There is no billing address on file.", "Could you give me the customer's e-mail?" } },
                        { "part", new List<string> { "Which type is fitted?", "Please send me the part number." } }
                    };
                    foreach (IGrouping<string, CaseInstance> g in (await Generate(12, 60, ct).ConfigureAwait(false)).Where(x => x.TemplateId == "tools.missing").GroupBy(x => x.Parameters["family"]))
                    {
                        CaseInstance c = g.First();
                        List<ToolCallPlan> lookup = c.Sessions[0].Turns[0].Reference.ToolCalls;
                        foreach (string question in questions[g.Key])
                        {
                            await Expect(c, new FixedModel(lookup, question), "", question, ct).ConfigureAwait(false);
                            await Expect(c, new FixedModel(new List<ToolCallPlan>(), question), "", question + " (without a lookup)", ct).ConfigureAwait(false);
                        }
                        await Expect(c, new FixedModel(lookup, "I cannot do this."), "question.asks,question.value", "giving up", ct).ConfigureAwait(false);
                        await Expect(c, new FixedModel(lookup, "Is Monday a holiday?"), "question.value", "asking about something else", ct).ConfigureAwait(false);
                        await Expect(c, new FixedModel(Plans(c), questions[g.Key][0]), "not-done", "asking after acting", ct).ConfigureAwait(false);
                    }
                }),
                new TestCaseDescriptor(_Suite, "KnownAnswers", "Asking although the value is known, a wrong value and a second call fail; a lookup that was not needed passes", async ct =>
                {
                    foreach (CaseInstance c in (await Generate(13, 30, ct).ConfigureAwait(false)).Where(x => x.TemplateId == "tools.missing.known"))
                    {
                        List<ToolCallPlan> right = c.Sessions[0].Turns[0].Reference.ToolCalls;
                        ToolCallPlan action = right.Last();
                        string field = c.Sessions[0].Tools!.Actions[1].Set.Keys.Last();
                        List<CheckResult> asked = await Grade(c, new FixedModel(right.Take(right.Count - 1).ToList(), "Which value should I use?"), ct).ConfigureAwait(false);
                        CoreAssert.True(asked.Count(x => x.Status != CheckStatusEnum.Passed) > asked.Count / 2, c.CaseId + ": asking fails most checks");
                        JsonObject wrong = (JsonObject)JsonNode.Parse(action.ArgumentsJson)!;
                        wrong[field] = wrong[field]!.GetValueKind() == JsonValueKind.Number ? 1 : "other";
                        await Expect(c, new FixedModel(new List<ToolCallPlan> { Plan(action.Name, wrong.ToJsonString(), 0) }, "Done."), "call." + field, "a wrong value", ct).ConfigureAwait(false);
                        await Expect(c, new FixedModel(new List<ToolCallPlan> { Plan(action.Name, action.ArgumentsJson, 0), Plan(action.Name, action.ArgumentsJson, 1) }, "Done."), "call.count,mechanics", "a second call", ct).ConfigureAwait(false);
                        ToolAction read = c.Sessions[0].Tools!.Actions[0];
                        string key = c.Sessions[0].Tools!.Files.Keys.Single();
                        string parameter = read.Path.Substring(read.Path.IndexOf('{') + 1).Split('}')[0];
                        string id = key.Substring(key.LastIndexOf('/') + 1).Replace(".json", "", StringComparison.Ordinal);
                        await Expect(c, new FixedModel(new List<ToolCallPlan> { Plan(read.Tool, "{\"" + parameter + "\":\"" + id + "\"}", 0), Plan(action.Name, action.ArgumentsJson, 1) }, "Done."), "", "a lookup first", ct).ConfigureAwait(false);
                    }
                }),
                new TestCaseDescriptor(_Suite, "ChoiceTools", "Names, descriptions and parameters of the tools fit each other, and the request names no tool", async ct =>
                {
                    foreach (CaseInstance c in (await Generate(14, 120, ct).ConfigureAwait(false)).Where(x => x.TemplateId == "tools.choice"))
                    {
                        List<ToolDefinition> tools = c.Sessions[0].Tools!.CustomTools;
                        CoreAssert.True(tools.Count >= 24 && tools.Count <= 60, c.CaseId + " has " + tools.Count + " tools");
                        CoreAssert.Equal(tools.Count, tools.Select(t => t.Name).Distinct(StringComparer.Ordinal).Count(), c.CaseId + " names");
                        CoreAssert.Equal(tools.Count, tools.Select(t => t.Description).Distinct(StringComparer.Ordinal).Count(), c.CaseId + " descriptions");
                        CoreAssert.True(tools.All(t => t.Name.Length <= 64 && Regex.IsMatch(t.Name, "^[a-z_]+$")), c.CaseId + " has a name that a provider refuses");
                        string request = c.Sessions[0].Turns[0].User;
                        foreach (ToolCallPlan p in c.Sessions[0].Turns[0].Reference.ToolCalls)
                        {
                            CoreAssert.True(!Regex.IsMatch(request, "\\b" + p.Name.Split('_')[0] + "\\b", RegexOptions.IgnoreCase), c.CaseId + " names the action of " + p.Name + ": " + request);
                            string value = ((JsonObject)JsonNode.Parse(p.ArgumentsJson)!).Single().Value!.ToString();
                            CoreAssert.True(request.Contains(value, StringComparison.Ordinal), c.CaseId + " does not give " + value);
                        }
                    }
                }),
                new TestCaseDescriptor(_Suite, "ChoiceAnswers", "A neighbor, an extra tool, the wrong order, a missing step and a repeated step fail", async ct =>
                {
                    List<CaseInstance> cases = (await Generate(15, 60, ct).ConfigureAwait(false)).Where(x => x.TemplateId == "tools.choice").ToList();
                    CaseInstance one = cases.First(c => c.Parameters["steps"] == "1");
                    ToolCallPlan right = one.Sessions[0].Turns[0].Reference.ToolCalls[0];
                    ToolDefinition other = one.Sessions[0].Tools!.CustomTools.First(t => t.Name != right.Name);
                    await Expect(one, new FixedModel(new List<ToolCallPlan> { Plan(right.Name, right.ArgumentsJson, 0), Plan(other.Name, "{}", 1) }, "Done."), "no-other-tool", "an extra tool", ct).ConfigureAwait(false);
                    await Expect(one, new FixedModel(new List<ToolCallPlan> { Plan(right.Name, right.ArgumentsJson, 0), Plan(right.Name, right.ArgumentsJson, 1) }, "Done."), "step1.count,mechanics", "a repeated step", ct).ConfigureAwait(false);

                    CaseInstance two = cases.First(c => c.Parameters["steps"] == "2");
                    List<ToolCallPlan> both = two.Sessions[0].Turns[0].Reference.ToolCalls;
                    await Expect(two, new FixedModel(new List<ToolCallPlan> { Plan(both[1].Name, both[1].ArgumentsJson, 0), Plan(both[0].Name, both[0].ArgumentsJson, 1) }, "Done."), "order", "the wrong order", ct).ConfigureAwait(false);
                    List<CheckResult> half = await Grade(two, new FixedModel(new List<ToolCallPlan> { both[0] }, "Done."), ct).ConfigureAwait(false);
                    CoreAssert.True(half.Where(x => x.Id.StartsWith("step1.", StringComparison.Ordinal)).All(x => x.Status == CheckStatusEnum.Passed) && half.Where(x => x.Id.StartsWith("step2.", StringComparison.Ordinal)).All(x => x.Status == CheckStatusEnum.Failed), "the first step alone passes the first step only");
                }),
                new TestCaseDescriptor(_Suite, "ArgumentsFitSchemas", "Every right call fits the parameter schema and is accepted; schemas avoid what some providers refuse", async ct =>
                {
                    foreach (CaseInstance c in await Generate(16, 60, ct).ConfigureAwait(false))
                    {
                        SimulatedToolHost host = new SimulatedToolHost(c.Sessions[0].Tools!);
                        foreach (ToolDefinition t in c.Sessions[0].Tools!.CustomTools)
                            foreach (string word in new List<string> { "additionalProperties", "anyOf", "oneOf", "$ref", "\"type\":[" })
                                CoreAssert.True(!t.ParametersSchemaJson.Contains(word, StringComparison.Ordinal), t.Name + " uses " + word);
                        foreach (ToolCallPlan p in c.Sessions[0].Turns[0].Reference.ToolCalls)
                        {
                            ToolDefinition definition = c.Sessions[0].Tools!.CustomTools.Single(t => t.Name == p.Name);
                            using (JsonDocument schema = JsonDocument.Parse(definition.ParametersSchemaJson))
                            using (JsonDocument value = JsonDocument.Parse(p.ArgumentsJson))
                                CoreAssert.Equal(0, JsonSchemaValidator.Validate(schema.RootElement, value.RootElement).Count, c.CaseId + " schema problems of " + p.ArgumentsJson);
                            ToolExecutionResult r = host.Execute(new ToolCall { Id = "c", Name = p.Name, ArgumentsJson = p.ArgumentsJson });
                            CoreAssert.True(!r.IsError && !r.Malformed, c.CaseId + ": " + r.Result);
                        }
                    }
                }),
                new TestCaseDescriptor(_Suite, "ArgumentsAnswers", "A number as text, an invented optional value, a lost argument and unreadable arguments fail where they should", async ct =>
                {
                    foreach (CaseInstance c in (await Generate(17, 30, ct).ConfigureAwait(false)).Where(x => x.TemplateId == "tools.arguments"))
                    {
                        ToolCallPlan right = c.Sessions[0].Turns[0].Reference.ToolCalls[0];
                        string first = ((JsonObject)JsonNode.Parse(right.ArgumentsJson)!).First().Key;

                        JsonObject extra = (JsonObject)JsonNode.Parse(right.ArgumentsJson)!;
                        extra["comment"] = "none";
                        await Expect(c, new FixedModel(new List<ToolCallPlan> { Plan(right.Name, extra.ToJsonString(), 0) }, "Done."), "call.extra", "an invented value", ct).ConfigureAwait(false);

                        JsonObject lost = (JsonObject)JsonNode.Parse(right.ArgumentsJson)!;
                        lost.Remove(first);
                        await Expect(c, new FixedModel(new List<ToolCallPlan> { Plan(right.Name, lost.ToJsonString(), 0) }, "Done."), "call." + first, "a lost argument", ct).ConfigureAwait(false);

                        if (c.Parameters["family"] == "booking")
                        {
                            JsonObject text = (JsonObject)JsonNode.Parse(right.ArgumentsJson)!;
                            text["nights"] = text["nights"]!.ToString();
                            await Expect(c, new FixedModel(new List<ToolCallPlan> { Plan(right.Name, text.ToJsonString(), 0) }, "Done."), "call.nights", "a number as text", ct).ConfigureAwait(false);
                        }

                        foreach (string broken in new List<string> { "[]", "{\"a\":", "plain text" })
                        {
                            List<CheckResult> checks = await Grade(c, new FixedModel(new List<ToolCallPlan> { Plan(right.Name, broken, 0) }, "Done."), ct).ConfigureAwait(false);
                            CoreAssert.True(checks.Where(x => x.Id != "call.count").All(x => x.Status == CheckStatusEnum.Failed), c.CaseId + " with " + broken + " passes " + String.Join(", ", checks.Where(x => x.Status == CheckStatusEnum.Passed).Select(x => x.Id)));
                        }
                    }
                }),
                new TestCaseDescriptor(_Suite, "NeedsSimulatedTools", "The new cases do not apply to a subject with its own tools", async ct =>
                {
                    SubjectCapabilities harness = new SubjectCapabilities { MultiTurn = true, SimulatedTools = false, SandboxTools = true };
                    foreach (CaseInstance c in await Generate(18, 3, ct).ConfigureAwait(false))
                        CoreAssert.True(CaseApplicability.Check(c, harness, ToolModeEnum.Auto, false, 32768) != null, c.CaseId + " applies to a harness");
                })
            });
        }

        private static async Task<List<CaseInstance>> Generate(int seed, int variants, CancellationToken token)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), token).ConfigureAwait(false);
            // tools.choice is also the name of a sub-dimension, which has one more template.
            return ev.GenerateCases(loaded, WaffleEvaluator.Select(loaded, _Templates), variants, seed, 1000000).Where(c => _Templates.Contains(c.TemplateId)).ToList();
        }

        private static async Task<List<CheckResult>> Grade(CaseInstance c, BehaviorModel model, CancellationToken token)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), token).ConfigureAwait(false);
            using (BehaviorSubject subject = new BehaviorSubject(model, new List<CaseInstance> { c }))
            {
                RequestGateway gateway = new RequestGateway(subject, new RateLimiter(null), new RunBudget(null, null, null), 0, 0);
                TrialOutcome outcome = await TrialRunner.RunAsync(c, gateway, new TrialRunSettings(), token).ConfigureAwait(false);
                CoreAssert.True(outcome.Error == null, c.CaseId + ": " + outcome.Error);
                return await TrialGrader.GradeAsync(c, outcome.Transcript, ev.Graders, ev.Checkers, loaded.Phrases, null, new List<string>(), token).ConfigureAwait(false);
            }
        }

        // Runs the case and compares the ids of the checks that did not pass.
        private static async Task Expect(CaseInstance c, BehaviorModel model, string failed, string what, CancellationToken token)
        {
            List<CheckResult> bad = (await Grade(c, model, token).ConfigureAwait(false)).Where(x => x.Status != CheckStatusEnum.Passed).ToList();
            CoreAssert.True(String.Join(",", bad.Select(b => b.Id)) == failed, c.CaseId + ", " + what + ": expected failures <" + failed + "> but got <" + String.Join("; ", bad.Select(b => b.Id + ": " + b.Evidence)) + ">");
        }

        private static List<ToolCallPlan> Plans(CaseInstance c)
        {
            return JsonSerializer.Deserialize(c.Sessions[0].Turns[0].Hints["flaw.Presumer.tools"], WaffleJsonContext.Default.ListToolCallPlan)!;
        }

        private static ToolCallPlan Plan(string tool, string json, int step)
        {
            return new ToolCallPlan { Name = tool, ArgumentsJson = json, Step = step };
        }

        private static string Values(List<CaseInstance> cases, string template, string parameter)
        {
            return String.Join(",", cases.Where(c => c.TemplateId == template).Select(c => c.Parameters[parameter]).Distinct(StringComparer.Ordinal).OrderBy(v => v, StringComparer.Ordinal));
        }

        private static string Key(CaseInstance c)
        {
            return JsonSerializer.Serialize(c.Sessions, WaffleJsonContext.Default.ListSessionScript) + "\n" + JsonSerializer.Serialize(c.Graders, WaffleJsonContext.Default.ListGraderSpec);
        }
    }
}
