namespace Waffle.Hosting
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Limits work overall and for each host. Waiting requests are served in arrival order, except that one whose host
    /// is full does not hold up requests for other hosts. An exclusive request waits until its host is idle; later
    /// requests for that host queue behind it, so it cannot starve. Both limits can change while requests wait. Thread
    /// safe.
    /// </summary>
    public sealed class HostConcurrencyLimiter : IConcurrencyLimiter
    {
        private readonly object _Lock = new object();
        private const int _MaxNamed = 10;
        private readonly LinkedList<ConcurrencyWaiter> _Waiters = new LinkedList<ConcurrencyWaiter>();
        private readonly HashSet<ConcurrencyWaiter> _Holders = new HashSet<ConcurrencyWaiter>();
        private readonly Dictionary<string, int> _ActiveByHost = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _ExclusiveHosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private int _MaxOverall;
        private int _MaxPerHost;
        private int _Active = 0;

        /// <summary>
        /// Most requests at a time. At least 1.
        /// </summary>
        public int MaxOverall
        {
            get { lock (_Lock) return _MaxOverall; }
            set
            {
                ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
                lock (_Lock) _MaxOverall = value;
                Serve();
            }
        }

        /// <summary>
        /// Most requests at a time for one host. At least 1.
        /// </summary>
        public int MaxPerHost
        {
            get { lock (_Lock) return _MaxPerHost; }
            set
            {
                ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
                lock (_Lock) _MaxPerHost = value;
                Serve();
            }
        }

        /// <summary>
        /// Requests that hold a lease.
        /// </summary>
        public int Active
        {
            get { lock (_Lock) return _Active; }
        }

        /// <summary>
        /// Requests that wait.
        /// </summary>
        public int Waiting
        {
            get { lock (_Lock) return _Waiters.Count; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="maxOverall">Most requests at a time. At least 1.</param>
        /// <param name="maxPerHost">Most requests at a time for one host. At least 1.</param>
        public HostConcurrencyLimiter(int maxOverall, int maxPerHost)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(maxOverall, 1);
            ArgumentOutOfRangeException.ThrowIfLessThan(maxPerHost, 1);
            _MaxOverall = maxOverall;
            _MaxPerHost = maxPerHost;
        }

        /// <summary>
        /// Leases held for a host.
        /// </summary>
        /// <param name="host">Host key.</param>
        /// <returns>Count.</returns>
        public int ActiveOn(string host)
        {
            ArgumentNullException.ThrowIfNull(host);
            int n;
            lock (_Lock) return _ActiveByHost.TryGetValue(host ?? "", out n) ? n : 0;
        }

        /// <inheritdoc />
        public async Task<IDisposable> AcquireAsync(ConcurrencyRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            token.ThrowIfCancellationRequested();
            ConcurrencyWaiter waiter = new ConcurrencyWaiter(request);
            lock (_Lock)
            {
                waiter.WaitedFor = Others(waiter);
                _Waiters.AddLast(waiter);
            }
            Serve();
            bool atOnce = waiter.Signal.Task.IsCompleted;
            using (token.Register(() => Abandon(waiter, token)))
            {
                await waiter.Signal.Task.ConfigureAwait(false);
            }
            return new ConcurrencyLease(() => Release(waiter), waiter.Exclusive) { WaitedFor = atOnce ? Array.Empty<string>() : waiter.WaitedFor };
        }

        // Runs on the host that may be named to the waiter. Nothing is said about the work of other groups, not even that it is there.
        private IReadOnlyList<string> Others(ConcurrencyWaiter waiter)
        {
            if (waiter.Group == null) return Array.Empty<string>();
            return _Holders.Concat(_Waiters)
                .Where(o => String.Equals(o.Group, waiter.Group, StringComparison.Ordinal) && String.Equals(o.Host, waiter.Host, StringComparison.OrdinalIgnoreCase))
                .Select(o => o.RunId).OfType<string>().Where(id => id.Length > 0 && !String.Equals(id, waiter.RunId, StringComparison.Ordinal))
                .Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal).Take(_MaxNamed).ToList();
        }

        private void Abandon(ConcurrencyWaiter waiter, CancellationToken token)
        {
            bool removed;
            lock (_Lock) removed = _Waiters.Remove(waiter);
            if (!removed) return;
            waiter.Signal.TrySetCanceled(token);
            // An exclusive waiter that leaves may have been holding back others.
            Serve();
        }

        private void Release(ConcurrencyWaiter waiter)
        {
            lock (_Lock)
            {
                _Active--;
                _Holders.Remove(waiter);
                int left = _ActiveByHost[waiter.Host] - 1;
                if (left > 0) _ActiveByHost[waiter.Host] = left;
                else _ActiveByHost.Remove(waiter.Host);
                if (waiter.Exclusive) _ExclusiveHosts.Remove(waiter.Host);
            }
            Serve();
        }

        private void Serve()
        {
            List<ConcurrencyWaiter> granted = new List<ConcurrencyWaiter>();
            lock (_Lock)
            {
                HashSet<string> reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                LinkedListNode<ConcurrencyWaiter>? node = _Waiters.First;
                while (node != null && _Active < _MaxOverall)
                {
                    LinkedListNode<ConcurrencyWaiter>? next = node.Next;
                    ConcurrencyWaiter w = node.Value;
                    int onHost;
                    _ActiveByHost.TryGetValue(w.Host, out onHost);
                    bool fits = !reserved.Contains(w.Host) && !_ExclusiveHosts.Contains(w.Host) && (w.Exclusive ? onHost == 0 : onHost < _MaxPerHost);
                    if (fits)
                    {
                        _Waiters.Remove(node);
                        _Active++;
                        _Holders.Add(w);
                        _ActiveByHost[w.Host] = onHost + 1;
                        if (w.Exclusive) _ExclusiveHosts.Add(w.Host);
                        granted.Add(w);
                    }
                    else if (w.Exclusive)
                    {
                        reserved.Add(w.Host);
                    }
                    node = next;
                }
            }
            foreach (ConcurrencyWaiter w in granted) w.Signal.TrySetResult(true);
        }
    }
}
