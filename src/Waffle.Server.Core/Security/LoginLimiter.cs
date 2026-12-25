namespace Waffle.Server.Core.Security
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Server.Core.Settings;

    /// <summary>
    /// Counts sign-in attempts by address and failures by account. Counts live in memory and start again with the server.
    /// Thread safe.
    /// </summary>
    public sealed class LoginLimiter
    {
        private const int _MaxKeys = 100000;
        private readonly SecuritySettings _Settings;
        private readonly Func<DateTime> _Clock;
        private readonly object _Lock = new object();
        private readonly Dictionary<string, Queue<DateTime>> _Attempts = new Dictionary<string, Queue<DateTime>>();
        private readonly Dictionary<string, Queue<DateTime>> _Failures = new Dictionary<string, Queue<DateTime>>();

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="settings">Limits, read at each call.</param>
        /// <param name="clock">Current time in UTC. Null uses the system clock.</param>
        public LoginLimiter(SecuritySettings settings, Func<DateTime>? clock = null)
        {
            _Settings = Require.NotNull(settings, nameof(settings));
            _Clock = clock ?? (() => DateTime.UtcNow);
        }

        /// <summary>
        /// Count an attempt before the password is checked.
        /// </summary>
        /// <param name="account">Account.</param>
        /// <param name="address">Caller address.</param>
        /// <returns>Seconds to wait, or null when the attempt may go on.</returns>
        public int? Begin(string account, string address)
        {
            Require.NotNull(account, nameof(account));
            Require.NotNull(address, nameof(address));
            DateTime now = _Clock();
            lock (_Lock)
            {
                int? wait = Wait(_Failures, account, now, TimeSpan.FromMinutes(_Settings.LoginLockoutMinutes), _Settings.LoginMaxFailures)
                    ?? Wait(_Attempts, address, now, TimeSpan.FromMinutes(1), _Settings.LoginMaxPerMinute);
                if (wait == null) Add(_Attempts, address, now, TimeSpan.FromMinutes(1));
                return wait;
            }
        }

        /// <summary>
        /// Count a wrong password.
        /// </summary>
        /// <param name="account">Account.</param>
        public void Fail(string account)
        {
            Require.NotNull(account, nameof(account));
            lock (_Lock) Add(_Failures, account, _Clock(), TimeSpan.FromMinutes(_Settings.LoginLockoutMinutes));
        }

        /// <summary>
        /// Forget the failures of an account after a correct password.
        /// </summary>
        /// <param name="account">Account.</param>
        public void Succeed(string account)
        {
            Require.NotNull(account, nameof(account));
            lock (_Lock) _Failures.Remove(account);
        }

        private static int? Wait(Dictionary<string, Queue<DateTime>> counts, string key, DateTime now, TimeSpan window, int limit)
        {
            if (!counts.TryGetValue(key, out Queue<DateTime>? times)) return null;
            while (times.Count > 0 && times.Peek() <= now - window) times.Dequeue();
            if (times.Count < 1) counts.Remove(key);
            if (times.Count < limit) return null;
            return Math.Max(1, (int)Math.Ceiling((times.ElementAt(times.Count - limit) + window - now).TotalSeconds));
        }

        private static void Add(Dictionary<string, Queue<DateTime>> counts, string key, DateTime now, TimeSpan window)
        {
            if (!counts.TryGetValue(key, out Queue<DateTime>? times))
            {
                // Someone who sends random names must not fill the memory.
                if (counts.Count >= _MaxKeys) foreach (string old in counts.Where(c => c.Value.Last() <= now - window).Select(c => c.Key).ToList()) counts.Remove(old);
                if (counts.Count >= _MaxKeys) counts.Remove(counts.Keys.First());
                counts[key] = times = new Queue<DateTime>();
            }
            times.Enqueue(now);
        }
    }
}
