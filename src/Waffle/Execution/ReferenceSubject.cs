namespace Waffle.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Subjects;

    /// <summary>
    /// A subject that plays each case's reference response. Used by the suite self-test and as the Perfect stub
    /// model in tests. Thread safe.
    /// </summary>
    public class ReferenceSubject : ISubject
    {
        private readonly ReferenceOracle _Oracle;

        /// <inheritdoc />
        public SubjectInfo Info { get; } = new SubjectInfo { Access = AccessKindEnum.Custom, Model = "reference", Tools = "native" };

        /// <inheritdoc />
        public SubjectCapabilities Capabilities { get; } = new SubjectCapabilities { MultiTurn = true, SimulatedTools = true, SandboxTools = false, TokenUsage = true };

        /// <summary>
        /// Instantiate over a set of cases.
        /// </summary>
        /// <param name="cases">Cases. Not null.</param>
        public ReferenceSubject(IEnumerable<CaseInstance> cases)
        {
            cases = Guard.NoNulls(cases, nameof(cases));
            _Oracle = new ReferenceOracle(cases);
        }

        /// <inheritdoc />
        public Task<SubjectResponse> SendAsync(SubjectRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            token.ThrowIfCancellationRequested();
            ReferenceLookup? lookup = _Oracle.Find(request);
            if (lookup == null) throw new SubjectException("The reference subject received a request that matches no known case.");
            return Task.FromResult(ReferenceOracle.Reply(lookup));
        }

        /// <inheritdoc />
        public void Dispose()
        {
        }
    }
}
