namespace Test.Shared.Runs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Grading;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// What counts as given on a request, and that every behavior setting takes effect where a profile gives it.
    /// </summary>
    public static class RunSettingsTests
    {
        private const string _Suite = "RunSettings";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Run settings in effect", new List<TestCaseDescriptor>
            {
                Case("UntouchedRequest", "A new request gives no setting, and reading its defaults does not change that", UntouchedRequest),
                Case("GivenEvenWhenDefault", "Assigning a setting its default value counts as giving it", GivenEvenWhenDefault),
                Case("RequestRanges", "The new request properties reject values outside their ranges", RequestRanges),
                Case("LargeLimits", "Limits beyond the range of the settings are kept as no practical limit", LargeLimits),
                Case("ProfileBeatsUntouched", "A profile value applies over an untouched request, and a given request value over the profile", ProfileBeatsUntouchedAsync),
                Case("SelectionFromProfile", "The profile's selection applies only when the request names no dimensions", SelectionFromProfileAsync),
                Case("SeedFromProfile", "The seed comes from the request, then the profile", SeedFromProfileAsync),
                Case("UnknownNames", "Unknown dimension, sub-dimension and template names stop the run before any request", UnknownNamesAsync),
                Case("KnownButUnloaded", "A dimension of Waffle that is not loaded is not a mistake", KnownButUnloadedAsync),
                Case("InvalidInCode", "A profile built in code is checked too", InvalidInCodeAsync),
                Case("TrialsPerScope", "Trials differ by dimension, sub-dimension and template, and cases weigh the same", TrialsPerScopeAsync),
                Case("VariantsPerScope", "Variants and case targets differ by scope", VariantsPerScopeAsync),
                Case("MaxVariants", "maxVariantsPerTemplate limits one template", MaxVariantsAsync),
                Case("Enabled", "enabled false leaves out a dimension, sub-dimension or template", EnabledAsync),
                Case("NothingEnabled", "Turning everything off sends nothing and says so", NothingEnabledAsync),
                Case("SamplingPerScope", "Sampling values reach the requests of their scope", SamplingPerScopeAsync),
                Case("ToolsPerScope", "Tool mode and tool rounds differ by scope", ToolsPerScopeAsync),
                Case("ContextPerScope", "A context limit applies to its own scope", ContextPerScopeAsync),
                Case("RetriesPerScope", "Retries differ by scope", RetriesPerScopeAsync),
                Case("StreamingAndTimeouts", "Streaming, capture and request time limits reach the requests of their scope", StreamingAndTimeoutsAsync),
                Case("ErrorRules", "maxErrorRate and stopAfterIdenticalErrors come from the profile", ErrorRulesAsync),
                Case("PlanOrigins", "A plan holds the resolved settings with origins and counts trials per template", PlanOriginsAsync),
                Case("PlanSamplingWarning", "A plan warns when a model that takes no sampling settings is given some, and still sends them", PlanSamplingWarningAsync),
                Case("ReportFields", "The report holds profile, settings, labels and run id, and valid against schema 1.1", ReportFieldsAsync)
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Action body)
        {
            return new TestCaseDescriptor(_Suite, id, name, ct =>
            {
                body();
                return Task.CompletedTask;
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> body)
        {
            return new TestCaseDescriptor(_Suite, id, name, body);
        }

        private static string Given(RunSettings s)
        {
            return String.Join(",", RunSettingCatalog.All.Where(d => d.Get(s) != null).Select(d => d.Name));
        }

        private static void UntouchedRequest()
        {
            EvaluationRequest r = new EvaluationRequest();
            CoreAssert.True(r.Trials == 3 && r.Concurrency == 4 && r.MaxRetries == 4 && r.RetryBaseDelayMs == 1000 && r.MaxContextTokens == 32768 && r.MaxToolIterations == 12
                && r.MaxErrorRate == 0.05 && r.StopAfterIdenticalErrors == 5 && r.ToolMode == ToolModeEnum.Auto && r.Targets.MinPerDimension == 60, "the 0.1.0 defaults");
            CoreAssert.Equal("", Given(r.ExplicitSettings(RunStepEnum.Behavior)), "behavior");
            CoreAssert.Equal("", Given(r.ExplicitSettings(RunStepEnum.Judging)), "judging");
            CoreAssert.True(!r.DimensionsGiven, "dimensions");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => r.ExplicitSettings((RunStepEnum)9), "unknown step");
        }

        private static void GivenEvenWhenDefault()
        {
            EvaluationRequest r = new EvaluationRequest
            {
                Trials = 3, Concurrency = 4, MaxRetries = 4, RetryBaseDelayMs = 1000, MaxContextTokens = 32768, MaxToolIterations = 12, MaxErrorRate = 0.05, StopAfterIdenticalErrors = 5,
                ToolMode = ToolModeEnum.Auto, Variants = 2, Seed = 1, RequestsPerMinute = 60, MaxTokensTotal = 5, MaxCostUsd = 1, MaxRequests = 7, LimitsIncludeJudge = true, PauseBetweenTrialsMs = 0, TrialTimeoutSeconds = 9,
                StepTimeoutSeconds = 8, RunTimeoutSeconds = 7, OnTrialTimeout = "error", AttemptTimeoutSeconds = 6, FirstOutputTimeoutSeconds = 5, IdleTimeoutSeconds = 4, Streaming = StreamingModeEnum.Off,
                Sampling = new SamplingSettings { Temperature = 0, TopP = 1, MaxTokens = 5, ReasoningEffort = "low", Seed = 0 }, Votes = 1, VotePolicy = "majority"
            };
            r.Targets.MinPerDimension = 60;
            r.Targets.MinPerSubDimension = 0;
            r.Targets.MaxVariantsPerTemplate = 500;
            r.Dimensions = new List<string> { "quick" };
            string behavior = Given(r.ExplicitSettings(RunStepEnum.Behavior));
            string expected = String.Join(",", RunSettingCatalog.All.Where(d => d.Steps.Contains(RunStepEnum.Behavior) && d.Name != "enabled" && d.Name != "telemetryLevel" && d.Name != "captureContent").Select(d => d.Name));
            CoreAssert.Equal(expected, behavior, "every behavior setting a request can give");
            CoreAssert.Equal("attemptTimeoutSeconds,firstOutputTimeoutSeconds,idleTimeoutSeconds,votes,votePolicy,streaming", Given(r.ExplicitSettings(RunStepEnum.Judging)), "judging");
            CoreAssert.True(r.DimensionsGiven, "dimensions");
            CoreAssert.Equal("minCases", Given(new EvaluationRequest { Targets = new CaseTargets { MinPerDimension = 60 } }.ExplicitSettings(RunStepEnum.Behavior)), "one target");
        }

        private static void RequestRanges()
        {
            List<Action<EvaluationRequest>> bad = new List<Action<EvaluationRequest>>
            {
                r => r.AttemptTimeoutSeconds = 0, r => r.AttemptTimeoutSeconds = 7201, r => r.FirstOutputTimeoutSeconds = 0, r => r.FirstOutputTimeoutSeconds = 7201, r => r.IdleTimeoutSeconds = 0,
                r => r.IdleTimeoutSeconds = 7201, r => r.TrialTimeoutSeconds = 0, r => r.TrialTimeoutSeconds = 86401, r => r.StepTimeoutSeconds = 0, r => r.StepTimeoutSeconds = 604801,
                r => r.RunTimeoutSeconds = 0, r => r.RunTimeoutSeconds = 604801, r => r.PauseBetweenTrialsMs = -1, r => r.PauseBetweenTrialsMs = 600001, r => r.MaxRequests = 0,
                r => r.Votes = 0, r => r.Votes = 2, r => r.Votes = 17, r => r.VotePolicy = "most", r => r.VotePolicy = "", r => r.OnTrialTimeout = "skip", r => r.RunId = " ",
                r => r.Labels = null!, r => r.Judges = null!
            };
            for (int i = 0; i < bad.Count; i++)
            {
                Action<EvaluationRequest> set = bad[i];
                CoreAssert.Throws<WaffleConfigurationException>(() => set(new EvaluationRequest()), "bad value " + i);
            }
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new EvaluationRequest { Streaming = (StreamingModeEnum)9 }, "streaming");
            EvaluationRequest ok = new EvaluationRequest { AttemptTimeoutSeconds = 7200, TrialTimeoutSeconds = 86400, RunTimeoutSeconds = 604800, Votes = 15, MaxRequests = Int64.MaxValue, PauseBetweenTrialsMs = 600000 };
            ok.AttemptTimeoutSeconds = null;
            ok.Votes = null;
            ok.VotePolicy = null;
            ok.RunId = null;
            CoreAssert.True(ok.AttemptTimeoutSeconds == null && ok.Votes == null, "null clears");
        }

        private static void LargeLimits()
        {
            RunLimits l = new EvaluationRequest { MaxTokensTotal = Int64.MaxValue, MaxRequests = Int64.MaxValue }.ExplicitSettings(RunStepEnum.Behavior).Limits!;
            CoreAssert.True(l.MaxTokens == 9000000000000000 && l.MaxRequests == 9000000000000000, l.MaxTokens + " " + l.MaxRequests);
        }

        private static async Task ProfileBeatsUntouchedAsync(CancellationToken token)
        {
            RecordingSubject s = new RecordingSubject();
            EvaluationRequest r = RunFixture.Request(s, "\"behavior\":{\"trials\":2,\"temperature\":0.5}");
            EvaluationReport report = await RunFixture.RunAsync(r, token).ConfigureAwait(false);
            CoreAssert.True(report.Settings.Trials == 2 && report.Settings.Variants == 2 && report.Subject.Sampling.Temperature == 0.5, "profile values");
            CoreAssert.True(s.Received.All(x => x.Sampling.Temperature == 0.5) && s.Received.Count == 12, "requests: " + s.Received.Count);

            r = RunFixture.Request(new RecordingSubject(), "\"behavior\":{\"trials\":2,\"temperature\":0.5}");
            r.Trials = 3;
            r.Sampling = new SamplingSettings { Temperature = 0 };
            report = await RunFixture.RunAsync(r, token).ConfigureAwait(false);
            CoreAssert.True(report.Settings.Trials == 3 && report.Subject.Sampling.Temperature == 0, "request values, one of them equal to a default");
        }

        private static async Task SelectionFromProfileAsync(CancellationToken token)
        {
            EvaluationRequest r = RunFixture.Request(new RecordingSubject());
            r.Profile = RunProfileJson.Parse("{\"name\":\"p\",\"selection\":[\"code\"]}");
            EvaluationReport report = await RunFixture.RunAsync(r, token).ConfigureAwait(false);
            CoreAssert.Equal(2, report.Dimensions.Count, "the request's dimensions");
            EvaluationRequest open = new EvaluationRequest { Subject = new RecordingSubject(), IncludeBuiltInSuites = false, Seed = 1, Variants = 1, Trials = 1, Profile = r.Profile };
            open.SuiteSources.AddRange(r.SuiteSources);
            report = await RunFixture.RunAsync(open, token).ConfigureAwait(false);
            CoreAssert.Equal("code", String.Join(",", report.Dimensions.Select(d => d.Id)), "the profile's selection");
            CoreAssert.Equal("code", report.Selection.Requested, "requested");
        }

        private static async Task SeedFromProfileAsync(CancellationToken token)
        {
            EvaluationRequest r = RunFixture.Request(new RecordingSubject());
            r.Profile = RunFixture.Profile("", "\"seed\":41,");
            CoreAssert.Equal(7, (await RunFixture.RunAsync(r, token).ConfigureAwait(false)).Settings.Seed, "request seed");
            r.Seed = null;
            CoreAssert.Equal(41, (await RunFixture.RunAsync(r, token).ConfigureAwait(false)).Settings.Seed, "profile seed");
        }

        private static async Task UnknownNamesAsync(CancellationToken token)
        {
            RecordingSubject s = new RecordingSubject();
            EvaluationRequest r = RunFixture.Request(s, "\"behavior\":{\"dimensions\":{\"writting\":{\"trials\":2}},\"subDimensions\":{\"code.two\":{\"trials\":2}}},\"judging\":{\"templates\":{\"writing.z\":{\"votes\":3}}}");
            string[] expected = { "$.steps.behavior.dimensions['writting']", "$.steps.behavior.subDimensions['code.two']", "$.steps.judging.templates['writing.z']" };
            await RunFixture.RefusedAsync(() => RunFixture.RunAsync(r, token), expected).ConfigureAwait(false);
            await RunFixture.RefusedAsync(() => SuiteValidationTests.Evaluator().PlanAsync(r, token), expected).ConfigureAwait(false);
            CoreAssert.Equal(0, s.Received.Count, "requests");
        }

        private static async Task KnownButUnloadedAsync(CancellationToken token)
        {
            EvaluationReport report = await RunFixture.RunAsync(RunFixture.Request(new RecordingSubject(), "\"behavior\":{\"dimensions\":{\"honesty\":{\"trials\":2}}}"), token).ConfigureAwait(false);
            CoreAssert.True(report.Complete && !report.ResolvedSettings!.Any(x => x.Name == "honesty"), "runs, and lists only what was selected");
        }

        private static async Task InvalidInCodeAsync(CancellationToken token)
        {
            EvaluationRequest r = RunFixture.Request(new RecordingSubject());
            r.Profile = new RunProfile { Name = "p" };
            r.Profile.Step(RunStepEnum.Behavior).For(SettingScopeEnum.Template, "writing.a").MinCases = 5;
            await RunFixture.RefusedAsync(() => RunFixture.RunAsync(r, token), "$.steps.behavior.templates['writing.a'].minCases").ConfigureAwait(false);
            r.Profile = new RunProfile { Name = "p" };
            r.Profile.Defaults.Limits = new RunLimits { MaxCostUsd = 1 };
            await RunFixture.RefusedAsync(() => RunFixture.RunAsync(r, token), "limits.maxCostUsd", "prices").ConfigureAwait(false);
        }

        private static async Task TrialsPerScopeAsync(CancellationToken token)
        {
            // writing.a answers wrong in half of its four trials; writing.b has one trial and is always right.
            int wrong = 0;
            RecordingSubject s = new RecordingSubject((q, t) =>
            {
                SubjectResponse red = RecordingSubject.Red();
                if (RecordingSubject.TemplateOf(q) == "writing.a" && Interlocked.Increment(ref wrong) % 2 == 0) red.Content = "blue";
                return Task.FromResult(red);
            });
            EvaluationRequest r = RunFixture.Request(s, "\"behavior\":{\"concurrency\":1,\"dimensions\":{\"writing\":{\"trials\":4},\"code\":{\"trials\":3}},\"subDimensions\":{\"writing.two\":{\"trials\":2}},\"templates\":{\"writing.b\":{\"trials\":1}}}");
            EvaluationReport report = await RunFixture.RunAsync(r, token).ConfigureAwait(false);
            CoreAssert.Equal("8,2,6", RunFixture.Trials(report, "writing.a").Count + "," + RunFixture.Trials(report, "writing.b").Count + "," + RunFixture.Trials(report, "code.a").Count, "trials of writing.a, writing.b and code.a");
            CoreAssert.True(report.Cases.Where(c => c.Template == "writing.a").All(c => c.Score == 0.5), "case scores are means of trials");
            CoreAssert.Equal(0.75, report.Dimensions.Single(d => d.Id == "writing").Score ?? -1, "sub-dimensions 0.5 and 1 combine without weighing trials");
            CoreAssert.Equal(1, report.Settings.Trials, "base trials");
        }

        private static async Task VariantsPerScopeAsync(CancellationToken token)
        {
            EvaluationReport report = await RunFixture.RunAsync(RunFixture.Request(new RecordingSubject(), "\"behavior\":{\"dimensions\":{\"code\":{\"variants\":5}},\"templates\":{\"writing.a\":{\"variants\":3}}}"), token).ConfigureAwait(false);
            CoreAssert.Equal("3,2,2,5", Count(report, "writing.a") + "," + Count(report, "writing.b") + "," + Count(report, "writing.j") + "," + Count(report, "code.a"), "fixed variants");
            report = await RunFixture.RunAsync(RunFixture.Request(new RecordingSubject(), "\"behavior\":{\"dimensions\":{\"writing\":{\"minCases\":12}},\"subDimensions\":{\"writing.two\":{\"minCasesPerSubDimension\":9}}}"), token).ConfigureAwait(false);
            CoreAssert.True(Count(report, "writing.b") >= 9 && Count(report, "writing.a") + Count(report, "writing.b") >= 12 && Count(report, "code.a") == 2, "targets: " + Count(report, "writing.a") + ", " + Count(report, "writing.b") + "; code keeps its variants: " + Count(report, "code.a"));
            report = await RunFixture.RunAsync(RunFixture.Request(new RecordingSubject(), "\"behavior\":{\"minCases\":8,\"templates\":{\"writing.a\":{\"variants\":1}}}"), token).ConfigureAwait(false);
            CoreAssert.True(Count(report, "writing.a") == 1 && Count(report, "writing.b") == 7 && Count(report, "code.a") == 8, "a fixed template counts toward the target: " + Count(report, "writing.a") + ", " + Count(report, "writing.b") + ", " + Count(report, "code.a"));
        }

        private static int Count(EvaluationReport report, string template)
        {
            return report.Cases.Count(c => c.Template == template);
        }

        private static async Task MaxVariantsAsync(CancellationToken token)
        {
            EvaluationReport report = await RunFixture.RunAsync(RunFixture.Request(new RecordingSubject(), "\"behavior\":{\"minCases\":10,\"templates\":{\"code.a\":{\"maxVariantsPerTemplate\":4}}}"), token).ConfigureAwait(false);
            CoreAssert.True(Count(report, "code.a") == 4 && Count(report, "writing.a") + Count(report, "writing.b") >= 10, "cases: " + Count(report, "code.a"));
            CoreAssert.True(report.Warnings.Any(w => w.Contains("code", StringComparison.Ordinal) && w.Contains("below the target of 10", StringComparison.Ordinal)), "the shortfall is reported");
        }

        private static async Task EnabledAsync(CancellationToken token)
        {
            Dictionary<string, string> cases = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "\"dimensions\":{\"code\":{\"enabled\":false}}", "writing.a,writing.b" },
                { "\"subDimensions\":{\"writing.two\":{\"enabled\":false}}", "code.a,writing.a" },
                { "\"templates\":{\"writing.a\":{\"enabled\":false}}", "code.a,writing.b" },
                { "\"dimensions\":{\"writing\":{\"enabled\":false}},\"templates\":{\"writing.b\":{\"enabled\":true}}", "code.a,writing.b" },
                { "\"enabled\":false,\"dimensions\":{\"code\":{\"enabled\":true}}", "code.a" }
            };
            foreach (KeyValuePair<string, string> c in cases)
            {
                RecordingSubject s = new RecordingSubject();
                EvaluationReport report = await RunFixture.RunAsync(RunFixture.Request(s, "\"behavior\":{" + c.Key + "}"), token).ConfigureAwait(false);
                CoreAssert.Equal(c.Value, String.Join(",", s.Received.Select(RecordingSubject.TemplateOf).Distinct().OrderBy(t => t, StringComparer.Ordinal)), c.Key);
                CoreAssert.True(report.Selection.Dimensions.Contains("code") == c.Value.Contains("code.a", StringComparison.Ordinal), "selection lists what runs");
            }
        }

        private static async Task NothingEnabledAsync(CancellationToken token)
        {
            RecordingSubject s = new RecordingSubject();
            EvaluationReport report = await RunFixture.RunAsync(RunFixture.Request(s, "\"behavior\":{\"enabled\":false}"), token).ConfigureAwait(false);
            CoreAssert.True(s.Received.Count == 0 && report.Cases.Count == 0 && report.Overall.Score == null && report.Warnings.Any(w => w.Contains("turned off", StringComparison.Ordinal)), String.Join(" / ", report.Warnings));

            // A run that only measures has no cases on purpose. Without its own switch, the empty selection is still worth a warning.
            EvaluationPlan plan = await SuiteValidationTests.Evaluator().PlanAsync(RunFixture.Request(new RecordingSubject(), "\"behavior\":{\"enabled\":false},\"performance\":{}"), token).ConfigureAwait(false);
            CoreAssert.True(plan.Cases.Count == 0 && (plan.Messages == null || !plan.Messages.Any(m => m.Code == ReportMessageCodes.NothingEnabled)), "only a measurement");
            foreach (string steps in new[] { "\"behavior\":{\"enabled\":false},\"performance\":{\"enabled\":false}", "\"behavior\":{\"dimensions\":{\"code\":{\"enabled\":false},\"writing\":{\"enabled\":false}}},\"performance\":{}" })
                CoreAssert.True((await SuiteValidationTests.Evaluator().PlanAsync(RunFixture.Request(new RecordingSubject(), steps), token).ConfigureAwait(false)).Messages!.Any(m => m.Code == ReportMessageCodes.NothingEnabled), steps);
        }

        private static async Task SamplingPerScopeAsync(CancellationToken token)
        {
            RecordingSubject s = new RecordingSubject();
            await RunFixture.RunAsync(RunFixture.Request(s, "\"behavior\":{\"temperature\":0.1,\"maxTokens\":50,\"dimensions\":{\"writing\":{\"temperature\":0.2,\"topP\":0.9}},\"subDimensions\":{\"writing.two\":{\"reasoningEffort\":\"high\"}},\"templates\":{\"writing.b\":{\"temperature\":0.3,\"samplingSeed\":5}}}"), token).ConfigureAwait(false);
            Sampled(s, "code.a", new SamplingSettings { Temperature = 0.1, MaxTokens = 50 });
            Sampled(s, "writing.a", new SamplingSettings { Temperature = 0.2, TopP = 0.9, MaxTokens = 50 });
            Sampled(s, "writing.b", new SamplingSettings { Temperature = 0.3, TopP = 0.9, MaxTokens = 50, ReasoningEffort = "high", Seed = 5 });
        }

        private static void Sampled(RecordingSubject s, string template, SamplingSettings e)
        {
            CoreAssert.True(s.Of(template).Count > 0 && s.Of(template).All(r => r.Sampling.Temperature == e.Temperature && r.Sampling.TopP == e.TopP && r.Sampling.MaxTokens == e.MaxTokens && r.Sampling.ReasoningEffort == e.ReasoningEffort && r.Sampling.Seed == e.Seed), template);
        }

        private static async Task ToolsPerScopeAsync(CancellationToken token)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            EvaluationRequest r = new EvaluationRequest { Subject = new RecordingSubject(), Seed = 3, Dimensions = new List<string> { "tools", "agency" } };
            r.Profile = RunFixture.Profile("\"behavior\":{\"dimensions\":{\"agency\":{\"toolMode\":\"off\"}}}");
            EvaluationPlan plan = await ev.PlanAsync(r, token).ConfigureAwait(false);
            CoreAssert.True(plan.Cases.Where(c => c.Case.Dimension == "agency" && c.Case.Sessions.Any(x => x.Tools != null)).All(c => !c.Applicable && c.Reason!.Contains("tool mode is off", StringComparison.Ordinal)), "agency needs tools");
            CoreAssert.True(plan.Cases.Any(c => c.Case.Dimension == "tools" && c.Case.Sessions.Any(x => x.Tools != null) && c.Applicable), "the tools dimension keeps them");

            // A subject that always calls a tool stops at the limit of its scope.
            Dictionary<string, int> perCase = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (int rounds in new[] { 2, 5 })
            {
                int sent = 0;
                RecordingSubject loop = new RecordingSubject((q, t) =>
                {
                    Interlocked.Increment(ref sent);
                    return Task.FromResult(new SubjectResponse { ToolCalls = new List<ToolCall> { new ToolCall { Id = "a", Name = "list_files", ArgumentsJson = "{}" } } });
                });
                string template = plan.Cases.First(c => c.Case.Dimension == "tools" && c.Applicable && c.Case.ToolIterations == null && c.Case.Sessions.Count == 1 && c.Case.Sessions[0].Turns.Count == 1 && c.Case.Sessions[0].Tools != null).Case.TemplateId;
                EvaluationRequest one = new EvaluationRequest { Subject = loop, Seed = 3, Dimensions = new List<string> { template } };
                one.Profile = RunFixture.Profile("\"behavior\":{\"maxToolIterations\":9,\"templates\":{\"" + template + "\":{\"maxToolIterations\":" + rounds + ",\"variants\":1}}}");
                EvaluationReport report = await ev.RunAsync(one, null, token).ConfigureAwait(false);
                perCase[rounds.ToString(System.Globalization.CultureInfo.InvariantCulture)] = sent / Math.Max(1, report.Cases.Count);
            }
            CoreAssert.Equal(3, perCase["5"] - perCase["2"], "three more rounds of tools");
        }

        private static async Task ContextPerScopeAsync(CancellationToken token)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            EvaluationRequest r = new EvaluationRequest { Seed = 3, Dimensions = new List<string> { "context" } };
            r.Profile = RunFixture.Profile("\"behavior\":{\"maxContextTokens\":20000}");
            EvaluationPlan wide = await ev.PlanAsync(r, token).ConfigureAwait(false);
            string sub = wide.Cases.First(c => c.EstimatedInputTokens > 6000).Case.SubDimension;
            r.Profile = RunFixture.Profile("\"behavior\":{\"maxContextTokens\":20000,\"subDimensions\":{\"" + sub + "\":{\"maxContextTokens\":2000}}}");
            EvaluationPlan narrow = await ev.PlanAsync(r, token).ConfigureAwait(false);
            CoreAssert.True(narrow.Cases.Where(c => c.Case.SubDimension == sub && c.Applicable).All(c => c.EstimatedInputTokens <= 2000), "cases of " + sub + " fit 2000 tokens or do not apply");
            CoreAssert.Equal(Others(wide, sub), Others(narrow, sub), "other sub-dimensions are unchanged");
        }

        private static string Others(EvaluationPlan plan, string sub)
        {
            return String.Join(";", plan.Cases.Where(c => c.Case.SubDimension != sub).Select(c => c.Case.CaseId + "=" + c.EstimatedInputTokens));
        }

        private static async Task RetriesPerScopeAsync(CancellationToken token)
        {
            RecordingSubject s = new RecordingSubject((q, t) => throw new SubjectException("busy", 503, true));
            EvaluationReport report = await RunFixture.RunAsync(RunFixture.Request(s, "\"behavior\":{\"maxRetries\":1,\"stopAfterIdenticalErrors\":0,\"dimensions\":{\"code\":{\"maxRetries\":3}},\"templates\":{\"writing.b\":{\"maxRetries\":0}}}"), token).ConfigureAwait(false);
            CoreAssert.True(RunFixture.Trials(report, "writing.a").All(t => t.Requests == 2 && t.Retries == 1), "one retry");
            CoreAssert.True(RunFixture.Trials(report, "code.a").All(t => t.Requests == 4 && t.Retries == 3), "three retries");
            CoreAssert.True(RunFixture.Trials(report, "writing.b").All(t => t.Requests == 1 && t.Retries == 0), "no retry");
        }

        private static async Task StreamingAndTimeoutsAsync(CancellationToken token)
        {
            RecordingSubject s = new RecordingSubject();
            s.Capabilities.AttemptTimeout = true;
            EvaluationReport report = await RunFixture.RunAsync(RunFixture.Request(s, "\"behavior\":{\"streaming\":\"auto\",\"attemptTimeoutSeconds\":30,\"captureContent\":true,\"dimensions\":{\"code\":{\"streaming\":\"on\",\"firstOutputTimeoutSeconds\":7,\"idleTimeoutSeconds\":8,\"captureContent\":false}},\"templates\":{\"writing.b\":{\"streaming\":\"off\",\"attemptTimeoutSeconds\":31}}}"), token).ConfigureAwait(false);
            CoreAssert.True(s.Of("writing.a").All(r => r.Streaming == StreamingModeEnum.Auto && r.AttemptTimeoutSeconds == 30 && r.FirstOutputTimeoutSeconds == null && r.CaptureContent), "writing.a");
            CoreAssert.True(s.Of("writing.b").All(r => r.Streaming == StreamingModeEnum.Off && r.AttemptTimeoutSeconds == 31), "writing.b");
            CoreAssert.True(s.Of("code.a").All(r => r.Streaming == StreamingModeEnum.On && r.AttemptTimeoutSeconds == 30 && r.FirstOutputTimeoutSeconds == 7 && r.IdleTimeoutSeconds == 8 && !r.CaptureContent), "code.a");
            CoreAssert.Equal("auto", report.Settings.Streaming ?? "", "the report's mode");
            RecordingSubject plain = new RecordingSubject();
            await RunFixture.RunAsync(RunFixture.Request(plain), token).ConfigureAwait(false);
            CoreAssert.True(plain.Received.All(r => r.Streaming == StreamingModeEnum.Off && r.AttemptTimeoutSeconds == null && !r.CaptureContent), "nothing changes without settings");
        }

        private static async Task ErrorRulesAsync(CancellationToken token)
        {
            int n = 0;
            RecordingSubject s = new RecordingSubject((q, t) => Interlocked.Increment(ref n) == 1 ? throw new SubjectException("bad", 400, false) : Task.FromResult(RecordingSubject.Red()));
            EvaluationReport strict = await RunFixture.RunAsync(RunFixture.Request(s, "\"behavior\":{}"), token).ConfigureAwait(false);
            CoreAssert.True(!strict.Complete && strict.IncompleteReason!.Contains("1 of 6 trials errored", StringComparison.Ordinal), strict.IncompleteReason ?? "complete");
            n = 0;
            EvaluationReport lax = await RunFixture.RunAsync(RunFixture.Request(s, "\"behavior\":{\"maxErrorRate\":0.5}"), token).ConfigureAwait(false);
            CoreAssert.True(lax.Complete && lax.Settings.MaxErrorRate == 0.5, "one error in six is allowed");
            RecordingSubject broken = new RecordingSubject((q, t) => throw new SubjectException("bad", 400, false));
            EvaluationReport stopped = await RunFixture.RunAsync(RunFixture.Request(broken, "\"behavior\":{\"concurrency\":1,\"stopAfterIdenticalErrors\":2}"), token).ConfigureAwait(false);
            CoreAssert.True(broken.Received.Count == 2 && stopped.IncompleteReason!.Contains("first 2 trials", StringComparison.Ordinal), broken.Received.Count + " requests: " + stopped.IncompleteReason);
        }

        private static async Task PlanOriginsAsync(CancellationToken token)
        {
            EvaluationRequest r = RunFixture.Request(null, "\"behavior\":{\"dimensions\":{\"code\":{\"trials\":4}}}");
            r.Concurrency = 9;
            EvaluationPlan plan = await SuiteValidationTests.Evaluator().PlanAsync(r, token).ConfigureAwait(false);
            CoreAssert.Equal(4 + 8, plan.Trials, "two cases each of writing.a and writing.b once, two of code.a four times");
            CoreAssert.Equal("trials = 1 (run)", Row(plan, "trials", null).ToString(), "run");
            CoreAssert.Equal("trials = 4 (dimension code)", Row(plan, "trials", "code").ToString(), "dimension");
            CoreAssert.Equal("concurrency = 9 (request)", Row(plan, "concurrency", null).ToString(), "request");
            CoreAssert.Equal("maxContextTokens = 32768 (default)", Row(plan, "maxContextTokens", null).ToString(), "default");
            CoreAssert.True(plan.Settings.All(x => x.Step == "behavior"), "no judging rows without a judge");
            r.Judge = new FakeJudge();
            plan = await SuiteValidationTests.Evaluator().PlanAsync(r, token).ConfigureAwait(false);
            CoreAssert.True(plan.Settings.Any(x => x.Step == "judging" && x.Setting == "votes" && x.Value == "1"), "judging rows with a judge");
        }

        private static ResolvedSettingInfo Row(EvaluationPlan plan, string setting, string? name)
        {
            return plan.Settings.Single(x => x.Setting == setting && x.Name == name && x.Step == "behavior");
        }

        private static async Task PlanSamplingWarningAsync(CancellationToken token)
        {
            RecordingSubject s = new RecordingSubject();
            s.Capabilities.Sampling = false;
            WaffleEvaluator ev = SuiteValidationTests.Evaluator();
            CoreAssert.True((await ev.PlanAsync(RunFixture.Request(s), token).ConfigureAwait(false)).Warnings.Count == 0, "no warning without sampling values");
            EvaluationRequest r = RunFixture.Request(s, "\"behavior\":{\"maxTokens\":9,\"dimensions\":{\"code\":{\"temperature\":0.4}}}");
            EvaluationPlan plan = await ev.PlanAsync(r, token).ConfigureAwait(false);
            CoreAssert.True(plan.Warnings.Count == 1 && plan.Warnings[0].Contains("temperature 0.4 (dimension code)", StringComparison.Ordinal), String.Join(" / ", plan.Warnings));
            await ev.RunAsync(r, null, token).ConfigureAwait(false);
            CoreAssert.True(s.Of("code.a").All(x => x.Sampling.Temperature == 0.4), "the value is still sent");
            s.Capabilities.Sampling = true;
            CoreAssert.Equal(0, (await ev.PlanAsync(r, token).ConfigureAwait(false)).Warnings.Count, "warnings for a model that takes them");
        }

        private static async Task ReportFieldsAsync(CancellationToken token)
        {
            EvaluationRequest r = RunFixture.Request(new RecordingSubject(), "\"judging\":{\"votes\":3}");
            r.Judge = new FakeJudge { PassWhen = "red" };
            r.RunId = "host-42";
            r.Labels["project"] = "alpha";
            EvaluationReport report = await RunFixture.RunAsync(r, token).ConfigureAwait(false);
            CoreAssert.True(report.SchemaVersion == "1.1" && report.RunId == "host-42" && report.Labels!["project"] == "alpha" && report.Profile!.Name == "fixture", "host fields");
            CoreAssert.True(report.ResolvedSettings!.Any(x => x.Setting == "votes" && x.Value == "3" && x.Origin == "step judging"), "resolved settings");
            r.Labels["project"] = "changed later";
            CoreAssert.Equal("alpha", report.Labels!["project"], "the report has its own labels");
            string json = JsonReportWriter.Serialize(report);
            CoreAssert.Equal(json, JsonReportWriter.Serialize(JsonReportWriter.Deserialize(json)), "round trip");
            EvaluationReport plain = await RunFixture.RunAsync(RunFixture.Request(new RecordingSubject()), token).ConfigureAwait(false);
            CoreAssert.True(plain.Profile == null && plain.Labels == null && plain.Judges == null && plain.RunId.StartsWith("wfr_", StringComparison.Ordinal), "nothing without them");
            CoreAssert.True(MarkdownReportWriter.Render(report).Contains("| Run profile | fixture |", StringComparison.Ordinal), "Markdown names the profile");
        }
    }
}
