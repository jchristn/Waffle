namespace Test.Shared.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Hosting;
    using Test.Shared.Core;
    using Test.Shared.KnownFlaw;
    using Test.Shared.Packs;
    using Test.Shared.Performance;
    using Test.Shared.Runs;
    using Test.Shared.Subjects;
    using Waffle;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Hosting;
    using Waffle.Judging;
    using Waffle.Packs;
    using Waffle.Performance;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;
    using Waffle.Subjects.Harness;
    using Waffle.Telemetry;

    /// <summary>
    /// Real runs, over sockets and processes, that together use every part of the library that makes records. Each secret is
    /// different, and the endpoints and the harness send theirs back.
    /// </summary>
    public static class RecordedRuns
    {
        /// <summary>
        /// Key of the subject.
        /// </summary>
        public const string ApiKey = "canary-api-key-7f3a";

        /// <summary>
        /// Value of an extra header of the subject.
        /// </summary>
        public const string HeaderValue = "canary-header-value-19bd";

        /// <summary>
        /// Key of the judge.
        /// </summary>
        public const string JudgeKey = "canary-judge-key-c04e";

        /// <summary>
        /// Value in the environment of the harness.
        /// </summary>
        public const string EnvironmentValue = "canary-environment-value-5512";

        /// <summary>
        /// Value given in SecretValues only.
        /// </summary>
        public const string ListedValue = "canary-listed-value-88aa";

        /// <summary>
        /// All of them.
        /// </summary>
        public static readonly string[] Canaries = { ApiKey, HeaderValue, JudgeKey, EnvironmentValue, ListedValue };

        private const string _Steps = "\"judging\":{\"votes\":3,\"streaming\":\"on\"},\"performance\":{\"warmupIterations\":1,\"repetitions\":2,\"inputTokens\":[200],\"outputTokens\":16,\"concurrencyLevels\":[1,2],\"streaming\":\"on\",\"maxRetries\":1},"
            + "\"packs\":{\"trials\":1,\"maxRetries\":1}";

        /// <summary>
        /// Answer like an OpenAI compatible endpoint that repeats every credential it receives. The first request and the first
        /// one of the performance step fail, and the first judge reply cannot be read.
        /// </summary>
        /// <returns>Server.</returns>
        public static PacedModelServer Endpoint()
        {
            int calls = 0;
            int judged = 0;
            int measured = 0;
            return new PacedModelServer(r =>
            {
                string echo = String.Join(" ", Canaries.Where(c => r.Headers.Contains(c, StringComparison.Ordinal) || r.Body.Contains(c, StringComparison.Ordinal)));
                bool judge = r.Body.Contains("VERDICT", StringComparison.Ordinal);
                bool performance = !judge && !r.Body.Contains("say red", StringComparison.Ordinal);
                PacedReply reply;
                if ((!judge && !performance && Interlocked.Increment(ref calls) == 1) || (performance && Interlocked.Increment(ref measured) == 1))
                    reply = PacedReply.Json(503, "{\"error\":{\"message\":\"overloaded, key was " + echo + "\"}}");
                else
                {
                    string text = !judge ? "red " + echo : Interlocked.Increment(ref judged) == 1 ? "I cannot say. " + echo : "EVIDENCE: it says red " + echo + "\\nVERDICT: PASS";
                    reply = r.AsksToStream() ? Stream("thinking about " + echo, text) : PacedReply.Json(200, "{\"model\":\"m-1-served\",\"choices\":[{\"finish_reason\":\"stop\",\"message\":{\"content\":\"" + text + "\"}}],\"usage\":{\"prompt_tokens\":100,\"completion_tokens\":12}}");
                }
                reply.Headers["x-request-id"] = "req-" + r.Index.ToString(CultureInfo.InvariantCulture);
                reply.Headers["x-ratelimit-remaining-requests"] = "99";
                if (reply.Status == 503) reply.Headers["Retry-After"] = "0";
                return reply;
            });
        }

        /// <summary>
        /// A subject for the endpoint.
        /// </summary>
        /// <param name="server">Endpoint. Not null.</param>
        /// <param name="key">Key.</param>
        /// <returns>Subject.</returns>
        public static OpenAiCompatibleSubject Subject(PacedModelServer server, string key = ApiKey)
        {
            ArgumentNullException.ThrowIfNull(server);
            ApiSubjectOptions o = new ApiSubjectOptions { Endpoint = new Uri(server.BaseUrl.TrimEnd('/') + "/v1"), Model = "m-1", ApiKey = key };
            if (key == ApiKey) o.Headers["x-team"] = HeaderValue;
            return new OpenAiCompatibleSubject(o);
        }

        /// <summary>
        /// Run cases, judge, performance step and packs step against the endpoint.
        /// </summary>
        /// <param name="sink">Where the records go, or null.</param>
        /// <param name="options">Options, or null.</param>
        /// <param name="change">Changes the request before the run, or null.</param>
        /// <param name="token">Token.</param>
        /// <returns>Report.</returns>
        public static async Task<EvaluationReport> EverythingAsync(ITelemetrySink? sink, TelemetryOptions? options, Action<EvaluationRequest>? change, CancellationToken token)
        {
            using (PacedModelServer server = Endpoint())
            using (OpenAiCompatibleSubject subject = Subject(server))
            using (SubjectJudge judge = new SubjectJudge(Subject(server, JudgeKey), new JudgeOptions { Kappa = 0.8, MaxRetries = 2 }) { RetryBaseDelayMs = 0 })
            using (Runs.RecordingLimiter limiter = new Runs.RecordingLimiter(8))
            using (FakeAgent agent = Agent())
            {
                EvaluationRequest request = RunFixture.Request(subject, _Steps);
                request.Profile = RunFixture.Profile(_Steps, "\"streaming\":\"on\",\"attemptTimeoutSeconds\":60,\"firstOutputTimeoutSeconds\":50,\"idleTimeoutSeconds\":40,\"temperature\":0.5,\"topP\":0.9,\"maxTokens\":64,\"reasoningEffort\":\"low\",\"samplingSeed\":3,");
                request.Judge = judge;
                request.Limiter = limiter;
                request.RunId = "run-everything";
                request.CommandLine = "waffle run --model m-1";
                request.Labels = new Dictionary<string, string> { ["team"] = "blue", ["note"] = "about " + ListedValue };
                request.SecretValues.Add(ListedValue);
                request.Pricing = new PricingSettings { InputPerMillionTokens = 1, OutputPerMillionTokens = 2 };
                request.Performance = new PerformanceRequest { Probes = new List<string> { PerformanceProbes.Latency, PerformanceProbes.Concurrency }, MinimumRateWindowMs = 0 };
                request.Packs = new PackStepRequest { Packs = new List<TaskPack> { Pack() }, Subject = agent, AllowCommands = true };
                request.Telemetry = options;
                request.TelemetrySink = sink;
                change?.Invoke(request);
                return await RunFixture.RunAsync(request, token).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Run one case of every built-in template against the model that answers with the references.
        /// </summary>
        /// <param name="sink">Where the records go, or null.</param>
        /// <param name="options">Options, or null.</param>
        /// <param name="model">Model, or null for the one that makes no mistake.</param>
        /// <param name="token">Token.</param>
        /// <returns>Report.</returns>
        public static async Task<EvaluationReport> BuiltInAsync(ITelemetrySink? sink, TelemetryOptions? options, BehaviorModel? model, CancellationToken token)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            EvaluationRequest request = FlawRunner.Request(new List<string> { "full" }, 1, 1);
            request.Concurrency = 4;
            EvaluationPlan plan = await ev.PlanAsync(request, token).ConfigureAwait(false);
            using (BehaviorSubject subject = new BehaviorSubject(model ?? new BehaviorModel(), plan.Cases.Select(c => c.Case)))
            {
                request.Subject = subject;
                request.Telemetry = options;
                request.TelemetrySink = sink;
                return await ev.RunAsync(request, null, token).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Run cases through a harness process that reports events.
        /// </summary>
        /// <param name="sink">Where the records go, or null.</param>
        /// <param name="options">Options, or null.</param>
        /// <param name="harness">Harness whose output the process imitates.</param>
        /// <param name="behavior">What the process does.</param>
        /// <param name="token">Token.</param>
        /// <returns>Report.</returns>
        public static async Task<EvaluationReport> HarnessAsync(ITelemetrySink? sink, TelemetryOptions? options, string harness, string behavior, CancellationToken token)
        {
            HarnessSubjectOptions o = new HarnessSubjectOptions { Harness = harness, ExecutablePath = FakeHarnessPaths.Dll(), Model = "fake-model", ExtraArguments = new List<string> { "--behavior", behavior }, EpisodeTimeoutSeconds = 120 };
            o.Environment["FAKE_HARNESS_VALUE"] = EnvironmentValue;
            using (HarnessSubject subject = new HarnessSubject(o))
            {
                await subject.DetectVersionAsync(token).ConfigureAwait(false);
                EvaluationRequest request = RunFixture.Request(subject);
                request.Variants = 1;
                request.MaxRetries = 0;
                request.Telemetry = options;
                request.TelemetrySink = sink;
                return await RunFixture.RunAsync(request, token).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// A subject written by a host, which measures its own requests over a connection with TLS, fails one kind of case for good,
        /// and changes the body of a request it repeats.
        /// </summary>
        /// <returns>Subject.</returns>
        public static RecordingSubject Hosted()
        {
            int calls = 0;
            return new RecordingSubject((r, t) =>
            {
                int call = Interlocked.Increment(ref calls);
                SubjectExchange x = new SubjectExchange
                {
                    Host = "model.example", StatusCode = 200, HttpVersion = "2", ConnectionOpened = true, DnsMs = 1, ConnectMs = 2, TlsMs = 3, HeadersMs = 4, FirstByteMs = 5, FirstToolCallMs = 6, FirstOutputMs = 6,
                    LastOutputMs = 9, TotalMs = 10, Streamed = true, StreamRequested = true, OutputParts = 2, RequestBody = "{\"call\":" + call.ToString(CultureInfo.InvariantCulture) + "}", ResponseBody = "{}"
                };
                bool refused = RecordingSubject.TemplateOf(r) == "code.a";
                x.StatusCode = call == 1 ? 503 : refused ? 400 : 200;
                if (call == 1) throw new SubjectException("try again", 503, true) { Exchange = x };
                if (refused) throw new SubjectException("refused for good", 400) { Exchange = x };
                return Task.FromResult(new SubjectResponse { Content = "red", Exchange = x, Usage = new TokenUsage { InputTokens = 10, OutputTokens = 2, CacheWriteTokens = 4 } });
            });
        }

        /// <summary>
        /// Stop a run at its token limit and finish it from its journal with a higher one.
        /// </summary>
        /// <param name="first">Records of the first part, or null.</param>
        /// <param name="second">Records of the second part, or null.</param>
        /// <param name="options">Options, or null.</param>
        /// <param name="token">Token.</param>
        /// <returns>Reports of both parts.</returns>
        public static async Task<List<EvaluationReport>> StoppedAndResumedAsync(ITelemetrySink? first, ITelemetrySink? second, TelemetryOptions? options, CancellationToken token)
        {
            MemoryJournal journal = new MemoryJournal();
            using (RecordingSubject subject = Hosted())
            {
                EvaluationRequest request = RunFixture.Request(subject);
                request.Concurrency = 1;
                request.Variants = 3;
                request.MaxErrorRate = 1;
                request.Judge = new VotingJudge("PEP");
                request.Votes = 3;
                request.Journal = journal;
                request.RunId = "run-in-parts";
                // A request without a limit of its own needs room for 1024 output tokens, so this is enough for the first few.
                request.MaxTokensTotal = 1060;
                request.Telemetry = options;
                request.TelemetrySink = first;
                EvaluationReport stopped = await RunFixture.RunAsync(request, token).ConfigureAwait(false);
                request.MaxTokensTotal = null;
                request.TelemetrySink = second;
                EvaluationReport whole = await SuiteValidationTests.Evaluator().ResumeAsync(request, journal, null, token).ConfigureAwait(false);
                return new List<EvaluationReport> { stopped, whole };
            }
        }

        /// <summary>
        /// Run a performance step of its own.
        /// </summary>
        /// <param name="sink">Where the records go, or null.</param>
        /// <param name="options">Options, or null.</param>
        /// <param name="subject">Subject. Not null.</param>
        /// <param name="token">Token.</param>
        /// <returns>Result.</returns>
        public static Task<PerformanceResult> PerformanceAsync(ITelemetrySink? sink, TelemetryOptions? options, ISubject subject, CancellationToken token)
        {
            PerformanceRequest request = new PerformanceRequest
            {
                Subject = subject,
                RunId = "run-performance",
                Probes = new List<string> { PerformanceProbes.Latency },
                Settings = new RunSettings { InputTokens = new List<int> { 200 }, OutputTokens = 16, Repetitions = 2, WarmupIterations = 0, MaxRetries = 1, Streaming = "on", RetryBaseDelayMs = 0 },
                Seed = 5,
                MinimumRateWindowMs = 0,
                Limiter = new HostConcurrencyLimiter(4, 2),
                Telemetry = options,
                TelemetrySink = sink
            };
            request.SecretValues.Add(ListedValue);
            return new PerformanceEvaluator().RunAsync(request, null, token);
        }

        /// <summary>
        /// An agent that changes files, and fails the first time it is asked.
        /// </summary>
        /// <returns>Agent.</returns>
        public static FakeAgent Agent()
        {
            return new FakeAgent(async (r, call, t) =>
            {
                if (call == 1) throw new SubjectException("busy", 503, true);
                await r.Workspace!.WriteAsync("value.txt", Encoding.UTF8.GetBytes("new\n"), t).ConfigureAwait(false);
                await r.Workspace.WriteAsync("added.txt", Encoding.UTF8.GetBytes("one\r\ntwo\r\n"), t).ConfigureAwait(false);
                return "done " + ListedValue;
            }) { Usage = new TokenUsage { InputTokens = 50, OutputTokens = 5 } };
        }

        /// <summary>
        /// A pack with a judged task and one with a command.
        /// </summary>
        /// <returns>Pack.</returns>
        public static TaskPack Pack()
        {
            return PackFiles().Valid();
        }

        /// <summary>
        /// The files of that pack.
        /// </summary>
        /// <returns>Builder.</returns>
        public static PackBuilder PackFiles()
        {
            PackBuilder b = new PackBuilder().Add("rubric.md", "The answer says done.");
            // The command lasts long enough to be measured. ping is the only way to wait in cmd without a console.
            string command = PackBuilder.HasShell
                ? PackBuilder.Sh("echo out; echo " + ListedValue + " >&2; sleep 0.3; grep -q new value.txt")
                : "{'executable':'cmd','arguments':['/d','/c','echo out&>&2 echo " + ListedValue + "&ping -n 2 127.0.0.1 >nul&findstr new value.txt>nul']}";
            b.Task("change", "{'type':'command','commands':[" + command + "]}");
            b.Task("explain", "{'type':'rubric','rubric':'rubric.md'}", ",'system':'Be brief.'");
            return b;
        }

        /// <summary>
        /// Every text a record holds, as the trace file states it.
        /// </summary>
        /// <param name="records">Records. Not null.</param>
        /// <returns>JSON lines.</returns>
        public static string Text(IEnumerable<TelemetryRecord> records)
        {
            ArgumentNullException.ThrowIfNull(records);
            return String.Join("\n", records.Select(r => Encoding.UTF8.GetString(TelemetryJson.Serialize(r))));
        }

        private static PacedReply Stream(string reasoning, string text)
        {
            string[] data =
            {
                "{\"model\":\"m-1-served\",\"choices\":[{\"index\":0,\"delta\":{\"reasoning_content\":\"" + reasoning + "\"}}]}",
                "{\"model\":\"m-1-served\",\"choices\":[{\"index\":0,\"delta\":{\"content\":\"" + text + "\"}}]}",
                "{\"choices\":[{\"index\":0,\"delta\":{\"content\":\" \"}}]}",
                "{\"choices\":[{\"index\":0,\"delta\":{},\"finish_reason\":\"stop\"}]}",
                "{\"choices\":[],\"usage\":{\"prompt_tokens\":100,\"completion_tokens\":12,\"prompt_tokens_details\":{\"cached_tokens\":40},\"completion_tokens_details\":{\"reasoning_tokens\":4}}}",
                "[DONE]"
            };
            foreach (string d in data.Take(data.Length - 1)) JsonDocument.Parse(d).Dispose();
            return new PacedReply(200, "text/event-stream", 0, data.Select((d, i) => ScriptedChunk.Text("data: " + d + "\n\n", i == 1 || i == 2 ? 2 : 0)));
        }
    }
}
