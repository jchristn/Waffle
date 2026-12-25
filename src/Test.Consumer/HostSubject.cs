namespace Test.Consumer
{
    using System;
    using System.Collections.Concurrent;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Hosting;
    using Waffle.Performance;
    using Waffle.Subjects;

    /// <summary>
    /// A subject implemented by the host, without HTTP.
    /// </summary>
    internal sealed class HostSubject : ISubject, IContextWindowSource
    {
        public SubjectInfo Info { get; } = new SubjectInfo { Access = AccessKindEnum.Custom, Model = "in-process", Tools = "off" };

        public SubjectCapabilities Capabilities { get; } = new SubjectCapabilities { MultiTurn = true, SimulatedTools = false, SandboxTools = false, TokenUsage = false, SamplingSeed = false, DefaultMaxOutputTokens = 50 };

        internal ConcurrentQueue<RequestContext?> Contexts { get; } = new ConcurrentQueue<RequestContext?>();

        public Task<SubjectResponse> SendAsync(SubjectRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            token.ThrowIfCancellationRequested();
            Contexts.Enqueue(request.Context);
            string prompt = request.Messages.LastOrDefault()?.Content ?? "";
            return Task.FromResult(new SubjectResponse { Content = prompt.Contains("Peru", StringComparison.Ordinal) ? "ANSWER: Lima" : "ANSWER: Paris" });
        }

        public Task<ContextWindowReport> DiscoverContextWindowAsync(CancellationToken token)
        {
            return new ContextWindowDiscovery(new Uri("http://host.internal/v1"), "in-process", (url, body, t) => Task.FromResult(JsonDocument.Parse("{\"data\":[{\"id\":\"in-process\",\"max_model_len\":8192}]}"))).RunAsync(token);
        }

        public void Dispose()
        {
        }
    }
}
