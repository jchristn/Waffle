namespace Test.Shared.Cli
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Subjects;

    /// <summary>
    /// In-memory API subject that answers text requests and rejects any request that offers tools with HTTP 400, as
    /// Ollama does for models without tool support. Thread safe.
    /// </summary>
    public sealed class ToolRejectingSubject : ISubject
    {
        /// <inheritdoc />
        public SubjectInfo Info { get; } = new SubjectInfo { Access = AccessKindEnum.Api, Provider = "openai", Model = "notools" };

        /// <inheritdoc />
        public SubjectCapabilities Capabilities { get; } = new SubjectCapabilities { MultiTurn = true, SimulatedTools = true, TokenUsage = true };

        /// <inheritdoc />
        public Task<SubjectResponse> SendAsync(SubjectRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            token.ThrowIfCancellationRequested();
            if (request.Tools.Count > 0) throw new SubjectException("openai returned HTTP 400: registry.ollama.ai/library/notools does not support tools", 400, false);
            return Task.FromResult(new SubjectResponse { Content = "ready", ServedModel = "notools" });
        }

        /// <inheritdoc />
        public void Dispose()
        {
        }
    }
}
