namespace Test.Consumer
{
    using System;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Subjects;

    /// <summary>
    /// A subject implemented by the host, without HTTP.
    /// </summary>
    internal sealed class HostSubject : ISubject
    {
        public SubjectInfo Info { get; } = new SubjectInfo { Access = AccessKindEnum.Custom, Model = "in-process", Tools = "off" };

        public SubjectCapabilities Capabilities { get; } = new SubjectCapabilities { MultiTurn = true, SimulatedTools = false, SandboxTools = false, TokenUsage = false };

        public Task<SubjectResponse> SendAsync(SubjectRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            token.ThrowIfCancellationRequested();
            string prompt = request.Messages.LastOrDefault()?.Content ?? "";
            return Task.FromResult(new SubjectResponse { Content = prompt.Contains("Peru", StringComparison.Ordinal) ? "ANSWER: Lima" : "ANSWER: Paris" });
        }

        public void Dispose()
        {
        }
    }
}
