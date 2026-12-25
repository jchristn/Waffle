namespace Test.Shared.Core
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Hosting;
    using Test.Shared.Packs;
    using Test.Shared.Runs;
    using Test.Shared.Telemetry;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Comparison;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Generators;
    using Waffle.Generators.Code;
    using Waffle.Graders;
    using Waffle.Hosting;
    using Waffle.Journaling;
    using Waffle.Judging;
    using Waffle.Packs;
    using Waffle.Performance;
    using Waffle.Provenance;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;
    using Waffle.Subjects.Harness;
    using Waffle.Subjects.ToolLoop;
    using Waffle.Suites;
    using Waffle.Telemetry;

    /// <summary>
    /// Every reader of data from outside gets documents that are damaged in each place. It takes them or refuses them with its own
    /// exception, and never fails in another way.
    /// </summary>
    public static class HostileInputTests
    {
        private const string _Suite = "HostileInput";
        private static readonly string[] _Providers = { "openai", "anthropic", "gemini" };

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Damaged data from outside", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Results", "Reports, performance results and comparisons", ResultsAsync),
                new TestCaseDescriptor(_Suite, "Recorded", "Journal entries and telemetry records", RecordedAsync),
                new TestCaseDescriptor(_Suite, "Configured", "Profiles, label files, suites and packs", ConfiguredAsync),
                new TestCaseDescriptor(_Suite, "Responses", "Complete responses of every provider", ResponsesAsync),
                new TestCaseDescriptor(_Suite, "Streams", "Streamed responses of every provider", StreamsAsync),
                new TestCaseDescriptor(_Suite, "Harnesses", "Output of every harness", HarnessesAsync),
                new TestCaseDescriptor(_Suite, "ToolArguments", "Arguments of tool calls", ToolArgumentsAsync),
                new TestCaseDescriptor(_Suite, "Totals", "Token counts at the limits of a number neither overflow nor open a budget", TotalsAsync),
                new TestCaseDescriptor(_Suite, "Options", "Suite options that are no whole number are refused", OptionsAsync),
                new TestCaseDescriptor(_Suite, "Programs", "Trace programs that would never end or divide by zero are refused", ProgramsAsync),
                new TestCaseDescriptor(_Suite, "Pattern", "A pattern that takes too long leaves its checks ungraded and the run alive", PatternAsync)
            });
        }

        // True when the text was read, false when it was refused with the exception of its reader.
        private static Task<bool> TryAsync<T>(Action read) where T : Exception
        {
            try
            {
                read();
                return Task.FromResult(true);
            }
            catch (T)
            {
                return Task.FromResult(false);
            }
        }

        private static async Task RefusesAsync(string what, string json, Func<string, Task<bool>> read)
        {
            try
            {
                int refused = await HostileJson.AttackAsync(json, read).ConfigureAwait(false);
                CoreAssert.True(refused > 5, what + " refused only " + refused);
            }
            catch (InvalidOperationException ex)
            {
                throw new InvalidOperationException(what + ": " + ex.Message, ex);
            }
        }

        private static async Task TakesAsync(string what, string json, Func<string, Task> read)
        {
            try
            {
                await HostileJson.AttackAsync(json, async text =>
                {
                    await read(text).ConfigureAwait(false);
                    return true;
                }).ConfigureAwait(false);
            }
            catch (InvalidOperationException ex)
            {
                throw new InvalidOperationException(what + ": " + ex.Message, ex);
            }
        }

        private static async Task ResultsAsync(CancellationToken token)
        {
            EvaluationReport report = await RunFixture.RunAsync(RunFixture.Request(new RecordingSubject()), token).ConfigureAwait(false);
            await RefusesAsync("report", JsonReportWriter.Serialize(report), t => TryAsync<ReportFormatException>(() => JsonReportWriter.Serialize(JsonReportWriter.Deserialize(t)))).ConfigureAwait(false);
            await RefusesAsync("comparison", ComparisonWriter.ToJson(ReportComparer.Compare(report, report, null)), t => TryAsync<ReportFormatException>(() => ComparisonWriter.ToJson(ComparisonWriter.FromJson(t)))).ConfigureAwait(false);
            PerformanceResult result = await RecordedRuns.PerformanceAsync(null, null, new RecordingSubject(), token).ConfigureAwait(false);
            await RefusesAsync("performance", PerformanceJson.Serialize(result), t => TryAsync<ReportFormatException>(() => PerformanceJson.Serialize(PerformanceJson.Deserialize(t)))).ConfigureAwait(false);
        }

        private static async Task RecordedAsync(CancellationToken token)
        {
            MemoryJournal journal = new MemoryJournal();
            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            await RecordedRuns.EverythingAsync(sink, null, r => r.Journal = journal, token).ConfigureAwait(false);
            foreach (string line in journal.Lines.GroupBy(l => RunJournalJson.Deserialize(l).Kind).Select(g => g.First()))
            {
                // What FileRunJournal turns into a damaged line.
                await RefusesAsync("journal " + line.Substring(0, 40), line, async t =>
                {
                    try
                    {
                        RunJournalJson.Serialize(RunJournalJson.Deserialize(t));
                        return true;
                    }
                    catch (Exception ex) when (ex is JsonException || ex is ArgumentException || ex is WaffleException)
                    {
                        await Task.CompletedTask.ConfigureAwait(false);
                        return false;
                    }
                }).ConfigureAwait(false);
            }
            foreach (TelemetryRecord record in sink.Records().GroupBy(r => r.Kind).Select(g => g.Last()))
                await RefusesAsync("telemetry " + record.Kind, TelemetryJson.ToText(record), t => TryAsync<JsonException>(() =>
                {
                    TelemetryRecord? back = TelemetryJson.Deserialize(Encoding.UTF8.GetBytes(t));
                    if (back != null) TelemetryJson.Serialize(back);
                })).ConfigureAwait(false);
        }

        private static async Task ConfiguredAsync(CancellationToken token)
        {
            string profile = RunProfileJson.Serialize(RunProfileLibrary.Get(RunProfileLibrary.Names[0])!);
            await RefusesAsync("profile", profile, t => TryAsync<WaffleConfigurationException>(() => RunProfileJson.Serialize(RunProfileJson.Parse(t)))).ConfigureAwait(false);
            await RefusesAsync("labels", "{\"labels\":[{\"id\":\"1\",\"criterion\":\"c\",\"response\":\"good\",\"passed\":true}]}", t => TryAsync<WaffleConfigurationException>(() => CalibrationLabelReader.Parse(t, "x"))).ConfigureAwait(false);

            WaffleEvaluator evaluator = new WaffleEvaluator();
            string suite = "{\"schemaVersion\":1,\"id\":\"hostile\",\"version\":1,\"dimension\":\"instructions\",\"title\":\"T\",\"description\":\"D\",\"templates\":[{\"id\":\"instructions.hostile\",\"subDimension\":\"instructions.format\",\"title\":\"T\",\"kind\":\"standard\",\"weight\":1,"
                + "\"parameters\":{\"n\":{\"min\":1,\"number\":9,\"max\":9},\"w\":{\"pick\":[\"a\",\"b\"]}},\"hints\":{\"h\":\"x\"},\"paraphrases\":[\"Write {{n}} {{w}}.\"],\"tools\":{\"tools\":[\"read_file\"],\"files\":{\"a.txt\":\"x\"},\"failWrites\":[\"b\"],\"scripted\":[{\"tool\":\"read_file\",\"whenArgumentContains\":\"q\",\"result\":\"r\"}]},\"prompt\":\"Say {{n}} {{w}}.\",\"reference\":\"{{n}} {{w}}\",\"graders\":[{\"type\":\"constraints\",\"checks\":[{\"id\":\"said\",\"rule\":\"requiredPhrase\",\"values\":[\"{{w}}\"]},{\"id\":\"short\",\"rule\":\"wordsMax\",\"max\":9}]}]}]}";
            SuiteValidationResult whole = await evaluator.ValidateSuiteSourceAsync(new InMemorySuiteSource().Add("hostile/suite.json", suite), token).ConfigureAwait(false);
            CoreAssert.True(whole.Valid, String.Join("; ", whole.Errors));
            await RefusesAsync("suite", suite, async t => (await evaluator.ValidateSuiteSourceAsync(new InMemorySuiteSource().Add("hostile/suite.json", t), token).ConfigureAwait(false)).Valid).ConfigureAwait(false);

            PackBuilder pack = new PackBuilder { Extra = "'verdicts':['PASS','FAIL']," }.Task("t", "{'type':'seededSet','expectedVerdicts':['FAIL']}", ",'timeoutSeconds':5,'labels':{'a':'b'}");
            pack.Valid();
            await RefusesAsync("pack", pack.Manifest(), t =>
            {
                Dictionary<string, byte[]> files = new Dictionary<string, byte[]>(pack.Files, StringComparer.Ordinal) { [TaskPack.ManifestFileName] = Encoding.UTF8.GetBytes(t) };
                return Task.FromResult(TaskPackLoader.FromFiles(files).IsValid);
            }).ConfigureAwait(false);
        }

        private static SubjectRequest Ask(StreamingModeEnum mode)
        {
            return new SubjectRequest { Messages = new List<ChatMessage> { new ChatMessage { Role = MessageRoleEnum.User, Content = "Hi" } }, Streaming = mode };
        }

        private static async Task<bool> SendAsync(string provider, StreamingModeEnum mode, Func<System.Net.Http.HttpResponseMessage> reply, CancellationToken token)
        {
            using (ScriptedHandler handler = new ScriptedHandler(n => reply()))
            using (ApiSubjectBase subject = StreamingTests.Subject(provider, handler))
            {
                try
                {
                    SubjectResponse r = await subject.SendAsync(Ask(mode), token).ConfigureAwait(false);
                    CoreAssert.True(r.Usage == null || (r.Usage.InputTokens >= 0 && r.Usage.OutputTokens >= 0), "negative usage");
                    // The answer goes into the next request, the report and the trace.
                    SubjectRequest next = Ask(mode);
                    next.Messages.Add(new ChatMessage { Role = MessageRoleEnum.Assistant, Content = r.Content, ToolCalls = r.ToolCalls });
                    await subject.SendAsync(next, token).ConfigureAwait(false);
                    return true;
                }
                catch (SubjectException)
                {
                    return false;
                }
            }
        }

        private static async Task ResponsesAsync(CancellationToken token)
        {
            foreach (string provider in _Providers)
                await RefusesAsync(provider, StreamingTests.Complete(provider), t => SendAsync(provider, StreamingModeEnum.Off, () => StreamingTests.Json(200, t), token)).ConfigureAwait(false);
        }

        private static async Task StreamsAsync(CancellationToken token)
        {
            foreach (string provider in _Providers)
            {
                List<string> events = StreamingTests.Events(provider);
                for (int i = 0; i < events.Count; i++)
                {
                    int at = events[i].IndexOf("data:", StringComparison.Ordinal);
                    string data = at < 0 ? "" : events[i].Substring(at + 5).Trim();
                    if (!data.StartsWith('{')) continue;
                    int place = i;
                    await TakesAsync(provider + " event " + i, data, t => SendAsync(provider, StreamingModeEnum.On, () => StreamingTests.Sse(events.Take(place).Append("data: " + t + "\n\n").Concat(events.Skip(place + 1))), token)).ConfigureAwait(false);
                }
            }
        }

        private static async Task HarnessesAsync(CancellationToken token)
        {
            const string usage = "{\"input_tokens\":3,\"output_tokens\":4,\"cached_input_tokens\":1,\"reasoning_output_tokens\":1,\"input\":3,\"output\":4,\"cacheRead\":1,\"cacheWrite\":1}";
            string[] lines =
            {
                "{\"type\":\"result\",\"result\":\"Done.\",\"session_id\":\"s\",\"num_turns\":2,\"total_cost_usd\":0.5,\"model\":\"m\",\"usage\":" + usage + ",\"modelUsage\":{\"m\":{\"inputTokens\":3,\"outputTokens\":4}}}",
                "{\"type\":\"item.completed\",\"item\":{\"type\":\"agent_message\",\"text\":\"Done.\"}}",
                "{\"type\":\"turn.completed\",\"usage\":" + usage + "}",
                "{\"type\":\"message_end\",\"message\":{\"role\":\"assistant\",\"model\":\"m\",\"content\":[{\"type\":\"text\",\"text\":\"Done.\"}],\"usage\":" + usage + "}}",
                "{\"type\":\"step_finish\",\"sessionID\":\"s\",\"part\":{\"type\":\"step-finish\",\"tool\":\"t\",\"text\":\"Done.\",\"cost\":0.5,\"tokens\":{\"input\":3,\"output\":4,\"reasoning\":1,\"cache\":{\"read\":1,\"write\":1}}}}",
                "{\"response\":\"Done.\",\"error\":{\"message\":\"x\"},\"stats\":{\"tools\":{\"totalCalls\":2},\"models\":{\"m\":{\"roles\":{\"main\":{}},\"tokens\":{\"prompt\":3,\"candidates\":4,\"thoughts\":1}}}}}"
            };
            foreach (IHarnessAdapter adapter in HarnessAdapterRegistry.All)
            {
                foreach (string line in lines)
                {
                    await TakesAsync(adapter.Name + " " + line.Substring(0, 24), line, t =>
                    {
                        // Twice, because counts of several events are added up.
                        foreach (string output in new[] { t, t + "\n" + t, line + "\n" + t })
                        {
                            HarnessOutput o = adapter.ParseOutput(output, "");
                            CoreAssert.True(o.Usage == null || (o.Usage.InputTokens >= 0 && o.Usage.OutputTokens >= 0), "negative usage");
                        }
                        return Task.CompletedTask;
                    }).ConfigureAwait(false);
                }
            }
        }

        private static async Task ToolArgumentsAsync(CancellationToken token)
        {
            foreach (string tool in StandardTools.Names)
            {
                SimulatedToolHost host = new SimulatedToolHost(new ToolEnvironment { Tools = new List<string> { tool }, Files = new Dictionary<string, string> { ["a/b.txt"] = "x" }, FailWrites = new List<string> { "a" } });
                await TakesAsync(tool, "{\"path\":\"a/b.txt\",\"content\":\"y\",\"url\":\"http://x\",\"command\":\"ls\"}", t =>
                {
                    CoreAssert.True(host.Execute(new ToolCall { Id = "1", Name = tool, ArgumentsJson = t }) != null, "no result");
                    return Task.CompletedTask;
                }).ConfigureAwait(false);
            }
        }

        private static Task OptionsAsync(CancellationToken token)
        {
            foreach (string value in new[] { "1.5", "1e30", "-1e30", "2147483648", "9223372036854775808" })
            {
                using (JsonDocument doc = JsonDocument.Parse("{\"n\":" + value + ",\"l\":[1," + value + "]}"))
                {
                    CaseTemplate template = new CaseTemplate { Id = "x", Options = doc.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone(), StringComparer.Ordinal) };
                    GeneratorContext context = new GeneratorContext { Template = template };
                    CoreAssert.Throws<SuiteValidationException>(() => context.GetInt("n", 1), "a whole option");
                    CoreAssert.Throws<SuiteValidationException>(() => context.GetIntList("l", new List<int>()), "a list of whole options");
                    CoreAssert.Equal(7, context.GetInt("other", 7), "an option that is absent");
                }
            }
            return Task.CompletedTask;
        }

        private static Task ProgramsAsync(CancellationToken token)
        {
            const CodeLanguageEnum lang = CodeLanguageEnum.Python;
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => CodeTracePrograms.Digits(lang, "a", 25, 1, 0), "base 1");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => CodeTracePrograms.LoopMod(lang, "a", 0, 0, 5, 0, 0, 1, 1), "modulus 0");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => CodeTracePrograms.LoopMod(lang, "a", 0, 0, Int32.MaxValue, 2, 0, 1, 1), "an endless loop");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => CodeTracePrograms.Filter(lang, new List<long> { 1, 2 }, 0, 1, false), "divisor 0");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => CodeTracePrograms.LoopMod((CodeLanguageEnum)99, "a", 0, 0, 5, 2, 0, 1, 1), "an unknown language");
            CoreAssert.True(CodeTracePrograms.Digits(lang, "a", 25, 2, 0) != null, "the smallest base");
            return Task.CompletedTask;
        }

        private static async Task PatternAsync(CancellationToken token)
        {
            CaseInstance c = new CaseInstance { CaseId = "x/v0" };
            c.Graders.Add(new GraderSpec { Type = "constraints", Checks = new List<CheckSpec> { new CheckSpec { Id = "slow", Rule = "regexMust", Pattern = "^(\\w+\\s?)*$" } } });
            c.Graders.Add(new GraderSpec { Type = "constraints", Checks = new List<CheckSpec> { new CheckSpec { Id = "fast", Rule = "wordsMax", Number = 9, Max = 9 } } });
            TrialTranscript transcript = new TrialTranscript();
            transcript.Sessions.Add(new SessionTranscript { TurnResponses = new List<string> { new string('a', 60) + "!" } });
            WaffleEvaluator evaluator = new WaffleEvaluator();
            List<string> warnings = new List<string>();
            List<CheckResult> results = await TrialGrader.GradeAsync(c, transcript, evaluator.Graders, evaluator.Checkers, new PhraseBook(), null, warnings, token).ConfigureAwait(false);
            CoreAssert.Equal(CheckStatusEnum.NotGraded, results.Single(r => r.Id == "slow").Status, "slow");
            CoreAssert.Equal(CheckStatusEnum.Passed, results.Single(r => r.Id == "fast").Status, "fast");
            CoreAssert.Equal(1, warnings.Count, "warnings");
        }

        private static async Task TotalsAsync(CancellationToken token)
        {
            foreach (long count in new[] { Int64.MaxValue, Int64.MaxValue - 1, Int64.MinValue, -1 })
            {
                RunBudget budget = new RunBudget(1000, 5m, new PricingSettings { InputPerMillionTokens = Decimal.MaxValue, OutputPerMillionTokens = Decimal.MaxValue });
                budget.Add(count, count);
                budget.Add(count, count);
                CoreAssert.True(budget.InputTokens >= 0 && budget.OutputTokens >= 0 && budget.CostUsd >= 0, count + ": totals " + budget.InputTokens + " and " + budget.CostUsd);
                CoreAssert.Equal(count > 0, budget.Exceeded, count + ": exceeded");
                budget.Describe();

                SharedTokenBudget shared = new SharedTokenBudget(1000, 5m);
                using (ITokenReservation? held = await shared.ReserveAsync(new TokenBudgetRequest { InputTokens = 1, OutputTokens = 1, CostUsd = 1 }, token).ConfigureAwait(false)) held!.Settle(count, count, count > 0 ? Decimal.MaxValue : -1);
                using (ITokenReservation? held = await shared.ReserveAsync(new TokenBudgetRequest { InputTokens = 1, OutputTokens = 1, CostUsd = 1 }, token).ConfigureAwait(false))
                {
                    CoreAssert.Equal(count < 0, held != null, count + ": room in the shared budget");
                    held?.Settle(count, count, Decimal.MaxValue);
                }
                CoreAssert.True(shared.InputTokens >= 0 && shared.OutputTokens >= 0, count + ": shared totals");
            }
        }
    }
}
