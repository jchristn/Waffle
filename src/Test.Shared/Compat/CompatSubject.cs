namespace Test.Shared.Compat
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Hashing;
    using Waffle.Subjects;

    /// <summary>
    /// Deterministic subject used to record reports with the published 0.1.0 package and to repeat the same runs with
    /// the current code: the reference response, replaced by "unsure" for a quarter of the prompts chosen by hash.
    /// </summary>
    public sealed class CompatSubject : ISubject
    {
        private readonly ReferenceSubject _Inner;

        /// <inheritdoc />
        public SubjectInfo Info { get; } = new SubjectInfo { Access = AccessKindEnum.Custom, Model = "compat", Tools = "native" };

        /// <inheritdoc />
        public SubjectCapabilities Capabilities
        {
            get { return _Inner.Capabilities; }
        }

        /// <summary>
        /// Instantiate for the cases of a plan.
        /// </summary>
        /// <param name="cases">Cases.</param>
        public CompatSubject(IEnumerable<CaseInstance> cases)
        {
            _Inner = new ReferenceSubject(cases);
        }

        /// <inheritdoc />
        public async Task<SubjectResponse> SendAsync(SubjectRequest request, CancellationToken token)
        {
            SubjectResponse r = await _Inner.SendAsync(request, token).ConfigureAwait(false);
            r.Usage = new TokenUsage { InputTokens = 11, OutputTokens = 7 };
            string prompt = request.Messages.First(m => m.Role == MessageRoleEnum.User).Content;
            if (r.ToolCalls.Count == 0 && Fnv1a.Hash64(prompt) % 4 == 0) r.Content = "unsure";
            return r;
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _Inner.Dispose();
        }
    }
}
