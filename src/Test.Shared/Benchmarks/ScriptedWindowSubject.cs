namespace Test.Shared.Benchmarks
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Waffle.Performance;
    using Waffle.Subjects;

    /// <summary>
    /// A model that follows a script and tells its context window.
    /// </summary>
    public sealed class ScriptedWindowSubject : ISubject, IContextWindowSource
    {
        private readonly ScriptedSubject _Inner;
        private readonly int _Window;

        /// <summary>
        /// Requests received.
        /// </summary>
        public int Requests
        {
            get { return _Inner.Requests; }
        }

        /// <inheritdoc />
        public SubjectInfo Info
        {
            get { return _Inner.Info; }
        }

        /// <inheritdoc />
        public SubjectCapabilities Capabilities
        {
            get { return _Inner.Capabilities; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="window">Window in tokens, at least 1.</param>
        /// <param name="reply">Reply function. Not null.</param>
        public ScriptedWindowSubject(int window, Func<SubjectRequest, SubjectResponse> reply)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(window, 1);
            ArgumentNullException.ThrowIfNull(reply);
            _Window = window;
            _Inner = new ScriptedSubject(reply);
        }

        /// <inheritdoc />
        public Task<ContextWindowReport> DiscoverContextWindowAsync(CancellationToken token)
        {
            return Task.FromResult(new ContextWindowReport { Findings = new List<ContextWindowFinding> { new ContextWindowFinding { Source = "script", Kind = ContextWindowKindEnum.Served, Tokens = _Window } } });
        }

        /// <inheritdoc />
        public Task<SubjectResponse> SendAsync(SubjectRequest request, CancellationToken token)
        {
            return _Inner.SendAsync(request, token);
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _Inner.Dispose();
        }
    }
}
