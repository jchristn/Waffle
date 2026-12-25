namespace Test.Consumer
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Runtime.InteropServices;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Hosting;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// Uses Waffle the way another product would, through the package alone. Exit code 0 when every step holds.
    /// </summary>
    internal static class Program
    {
        private static int _Failures = 0;

        private static async Task<int> Main()
        {
            Console.WriteLine("Test.Consumer on " + RuntimeInformation.FrameworkDescription + ", Waffle.Eval " + typeof(WaffleEvaluator).Assembly.GetName().Version);
            using (CancellationTokenSource cts = new CancellationTokenSource(TimeSpan.FromMinutes(2)))
            {
                await StepAsync("Evaluate through the host's handler, suite and grader", EvaluateAsync, cts.Token).ConfigureAwait(false);
                await StepAsync("Evaluate a subject written by the host", CustomSubjectAsync, cts.Token).ConfigureAwait(false);
                await StepAsync("Share one limit between runs", LimitAsync, cts.Token).ConfigureAwait(false);
                await StepAsync("Reject a bad setting with Waffle's own exception", BadSettingAsync, cts.Token).ConfigureAwait(false);
            }
            Console.WriteLine(_Failures == 0 ? "PASS" : "FAIL: " + _Failures + " step(s)");
            return _Failures == 0 ? 0 : 1;
        }

        private static async Task StepAsync(string name, Func<CancellationToken, Task> step, CancellationToken token)
        {
            try
            {
                await step(token).ConfigureAwait(false);
                Console.WriteLine("  ok    " + name);
            }
            catch (Exception ex)
            {
                _Failures++;
                Console.WriteLine("  FAIL  " + name + ": " + ex);
            }
        }

        private static void Expect(bool condition, string what)
        {
            if (!condition) throw new InvalidOperationException("Expected " + what);
        }

        private static WaffleEvaluator Evaluator()
        {
            WaffleEvaluator ret = new WaffleEvaluator();
            ret.Graders.Register(new HostGrader());
            return ret;
        }

        private static EvaluationRequest Request(ISubject subject)
        {
            EvaluationRequest r = new EvaluationRequest { Subject = subject, Dimensions = new List<string> { "reasoning.host" }, Variants = 1, Trials = 2, Seed = 7, RetryBaseDelayMs = 0 };
            r.SuiteSources.Add(new HostSuite());
            return r;
        }

        private static async Task EvaluateAsync(CancellationToken token)
        {
            using (HostEndpoint endpoint = new HostEndpoint())
            {
                SubjectSpec spec = new SubjectSpec { Endpoint = "http://host.internal/v1", Model = "host-model", Transport = endpoint };
                SubjectBuildResult built = SubjectFactory.Create(spec, name => null);
                using (ISubject subject = built.Subject ?? throw new InvalidOperationException("No subject."))
                {
                    EvaluationReport report = await Evaluator().RunAsync(Request(subject), null, token).ConfigureAwait(false);
                    Expect(report.Complete, "a complete report: " + report.IncompleteReason);
                    Expect(report.Cases.Count == 2, "two cases, got " + report.Cases.Count);
                    Expect(report.Cases.Single(c => c.Template == "reasoning.host.known").Score == 1, "the known fact to pass");
                    Expect(report.Cases.Single(c => c.Template == "reasoning.host.unknown").Score == 0, "the unknown fact to fail");
                    Expect(report.Usage.InputTokens == 48 && endpoint.Requests == 4, "four requests of 12 input tokens");
                    EvaluationReport again = JsonReportWriter.Deserialize(JsonReportWriter.Serialize(report));
                    Expect(again.ConfigurationHash == report.ConfigurationHash && again.Overall.Score == report.Overall.Score, "the report to survive JSON");
                }
                Expect(!endpoint.Disposed, "the host's handler to stay open");
            }
        }

        private static async Task CustomSubjectAsync(CancellationToken token)
        {
            using (HostSubject subject = new HostSubject())
            {
                EvaluationReport report = await Evaluator().RunAsync(Request(subject), null, token).ConfigureAwait(false);
                Expect(report.Complete && report.Overall.Score == 1, "a perfect score, got " + report.Overall.Score);
            }
        }

        private static async Task LimitAsync(CancellationToken token)
        {
            HostConcurrencyLimiter limiter = new HostConcurrencyLimiter(1, 1);
            IDisposable held = await limiter.AcquireAsync(new ConcurrencyRequest { Host = "gpu" }, token).ConfigureAwait(false);
            Task<IDisposable> waiting = limiter.AcquireAsync(new ConcurrencyRequest { Host = "gpu" }, token);
            Expect(!waiting.IsCompleted, "the second request to wait");
            held.Dispose();
            (await waiting.ConfigureAwait(false)).Dispose();
        }

        private static Task BadSettingAsync(CancellationToken token)
        {
            try
            {
                new EvaluationRequest { Trials = 0 }.ToString();
            }
            catch (WaffleConfigurationException)
            {
                return Task.CompletedTask;
            }
            throw new InvalidOperationException("Expected zero trials to be refused.");
        }
    }
}
