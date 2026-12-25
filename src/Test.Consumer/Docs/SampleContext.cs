namespace Test.Consumer.Docs
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle;
    using Waffle.Hosting;
    using Waffle.Packs;
    using Waffle.Performance;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Telemetry;

    /// <summary>
    /// The names that the shorter code samples of the documents take for granted. scripts/test-consumer.sh puts each sample into
    /// a class that derives from this one and compiles it; nothing is run.
    /// </summary>
    internal abstract class SampleContext
    {
        protected EvaluationRequest request = new EvaluationRequest();
        protected EvaluationRequest first = new EvaluationRequest();
        protected EvaluationRequest second = new EvaluationRequest();
        protected EvaluationRequest evaluation = new EvaluationRequest();
        protected PackEvaluationRequest packs = new PackEvaluationRequest();
        protected PerformanceRequest performance = new PerformanceRequest();
        protected WaffleEvaluator evaluator = new WaffleEvaluator();
        protected EvaluationReport? report = null;
        protected ISubject subject = new HostSubject();
        protected IConcurrencyLimiter limiter = new HostConcurrencyLimiter(1, 1);
        protected IProgress<PerformanceProgress>? progress = null;
        protected string schemaJson = "{}";
        protected Uri _Endpoint = new Uri("http://localhost");
        protected string _Model = "m";
        protected string runId = "r";
        protected TelemetryOptions options = new TelemetryOptions();
        protected ITelemetrySink sink = new HostTelemetrySink();

        protected void Report(AttemptTelemetry attempt)
        {
        }

        protected Task<string> DoTheWorkAsync(string prompt, string? folder)
        {
            return Task.FromResult(prompt + folder);
        }

        protected Task<System.Text.Json.JsonDocument> FetchAsync(Uri url, string? body, CancellationToken token)
        {
            return Task.FromResult(System.Text.Json.JsonDocument.Parse("{}"));
        }

        protected sealed class SignalReader : IPackVerdictReader
        {
            public PackVerdictReading Read(string output, System.Collections.Generic.IReadOnlyList<string> verdicts)
            {
                return new PackVerdictReading();
            }
        }

        protected sealed class PlanSchema : IPackOutputSchema
        {
            public string? FindProblem(string output)
            {
                return null;
            }
        }
    }
}
