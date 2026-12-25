namespace Waffle.Hosting
{
    using System;
    using System.Collections.Generic;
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
        private readonly LinkedList<ConcurrencyWaiter> _Waiters = new LinkedList<ConcurrencyWaiter>();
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
            ConcurrencyWaiter waiter = new ConcurrencyWaiter(request.Host ?? "", request.Exclusive);
            lock (_Lock) _Waiters.AddLast(waiter);
            Serve();
            using (token.Register(() => Abandon(waiter, token)))
            {
                await waiter.Signal.Task.ConfigureAwait(false);
            }
            return new ConcurrencyLease(() => Release(waiter), waiter.Exclusive);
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
