namespace Waffle.Hosting
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;

    /// <summary>
    /// A queued request of HostConcurrencyLimiter.
    /// </summary>
    internal sealed class ConcurrencyWaiter
    {
        private IReadOnlyList<string> _WaitedFor = Array.Empty<string>();

        internal string Host { get; }

        internal bool Exclusive { get; }

        internal string? RunId { get; }

        internal string? Group { get; }

        internal IReadOnlyList<string> WaitedFor
        {
            get { return _WaitedFor; }
            set { _WaitedFor = Guard.NoNulls(value, nameof(WaitedFor)).ToList(); }
        }

        internal TaskCompletionSource<bool> Signal { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        internal ConcurrencyWaiter(ConcurrencyRequest request)
        {
            Guard.NotNull(request, nameof(request));
            Host = request.Host;
            Exclusive = request.Exclusive;
            RunId = request.RunId;
            Group = request.Group;
        }
    }
}
