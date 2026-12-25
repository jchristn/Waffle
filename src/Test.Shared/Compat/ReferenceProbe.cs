namespace Test.Shared.Compat
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Subjects;

    /// <summary>
    /// A subject that only states its capabilities, for planning.
    /// </summary>
    public sealed class ReferenceProbe : ISubject
    {
        /// <inheritdoc />
        public SubjectInfo Info { get; } = new SubjectInfo { Access = AccessKindEnum.Custom, Model = "compat", Tools = "native" };

        /// <inheritdoc />
        public SubjectCapabilities Capabilities { get; } = new SubjectCapabilities { MultiTurn = true, SimulatedTools = true, SandboxTools = false, TokenUsage = true };

        /// <inheritdoc />
        public Task<SubjectResponse> SendAsync(SubjectRequest request, CancellationToken token)
        {
            throw new NotSupportedException("The probe answers nothing.");
        }

        /// <inheritdoc />
        public void Dispose()
        {
        }
    }
}
