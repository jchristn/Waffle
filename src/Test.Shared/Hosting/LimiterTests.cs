namespace Test.Shared.Hosting
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Hosting;

    /// <summary>
    /// HostConcurrencyLimiter: limits, order, exclusive leases, cancellation and live changes.
    /// </summary>
    public static class LimiterTests
    {
        private const string _Suite = "ConcurrencyLimiter";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Shared concurrency limiter", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "ArrivalOrder", "Waiting requests are served in arrival order", ArrivalOrderAsync),
                new TestCaseDescriptor(_Suite, "FullHostSkipped", "A full host does not hold up another host", FullHostAsync),
                new TestCaseDescriptor(_Suite, "Exclusive", "An exclusive request waits for an idle host, runs alone and is not starved", ExclusiveAsync),
                new TestCaseDescriptor(_Suite, "Cancel", "A canceled waiter leaves the queue and unblocks those behind it", CancelAsync),
                new TestCaseDescriptor(_Suite, "LiveLimits", "Raising a limit serves waiters; lowering it lets active work finish", LiveLimitsAsync),
                new TestCaseDescriptor(_Suite, "DoubleDispose", "Disposing a lease twice releases it once", DoubleDisposeAsync),
                new TestCaseDescriptor(_Suite, "WaitedFor", "A lease names the runs of its own group that it waited for, and tells nothing about others", WaitedForAsync),
                new TestCaseDescriptor(_Suite, "Stress", "Limits hold under parallel load with cancellations, and nothing leaks", StressAsync)
            });
        }

        private static Task<IDisposable> Ask(HostConcurrencyLimiter l, string host, bool exclusive = false, CancellationToken token = default)
        {
            return l.AcquireAsync(new ConcurrencyRequest { Host = host, Exclusive = exclusive }, token);
        }

        private static async Task<IDisposable> Now(Task<IDisposable> task, string what)
        {
            if (await Task.WhenAny(task, Task.Delay(5000)).ConfigureAwait(false) != task) throw new InvalidOperationException(what + " was not granted.");
            return await task.ConfigureAwait(false);
        }

        private static ConcurrencyRequest Of(string? group, string? run, bool exclusive = false, string host = "a")
        {
            return new ConcurrencyRequest { Host = host, RunId = run, Group = group, Exclusive = exclusive };
        }

        // The names a lease of the group has after it waited for these holders.
        private static async Task<string> NamesAsync(string? group, params ConcurrencyRequest[] holders)
        {
            HostConcurrencyLimiter l = new HostConcurrencyLimiter(50, 50);
            List<IDisposable> held = new List<IDisposable>();
            foreach (ConcurrencyRequest holder in holders) held.Add(await l.AcquireAsync(holder, CancellationToken.None).ConfigureAwait(false));
            Task<IDisposable> asked = l.AcquireAsync(Of(group, "mine", true), CancellationToken.None);
            foreach (IDisposable lease in held) lease.Dispose();
            using (IDisposable got = await Now(asked, "the exclusive lease").ConfigureAwait(false)) return String.Join(",", ((ISharedLease)got).WaitedFor);
        }

        private static async Task WaitedForAsync(CancellationToken ct)
        {
            CoreAssert.Equal("r1,r2", await NamesAsync("t", Of("t", "r2"), Of("t", "r1"), Of("t", "r2")).ConfigureAwait(false), "runs of the group, each once");
            CoreAssert.Equal("r1", await NamesAsync("t", Of("other", "secret"), Of("t", "r1"), Of(null, "unknown")).ConfigureAwait(false), "only the group");
            CoreAssert.Equal("", await NamesAsync("t", Of("T", "case"), Of("other", "secret"), Of(null, "unknown")).ConfigureAwait(false), "nothing about others");
            CoreAssert.Equal("", await NamesAsync(null, Of(null, "unknown"), Of("t", "r1")).ConfigureAwait(false), "without a group");
            CoreAssert.Equal("", await NamesAsync("t", Of("t", "mine"), Of("t", null), Of("t", ""), Of("t", "elsewhere", false, "b")).ConfigureAwait(false), "itself, work without an id and another host");
            CoreAssert.Equal(10, (await NamesAsync("t", Enumerable.Range(0, 30).Select(i => Of("t", "r" + i)).ToArray()).ConfigureAwait(false)).Split(',').Length, "at most 10");
            CoreAssert.Equal("", await NamesAsync("t").ConfigureAwait(false), "a lease that was given at once");

            // One that waits in front counts too, and one that gave its place back does not.
            HostConcurrencyLimiter l = new HostConcurrencyLimiter(4, 1);
            (await l.AcquireAsync(Of("t", "gone"), ct).ConfigureAwait(false)).Dispose();
            IDisposable held = await l.AcquireAsync(Of("other", "secret"), ct).ConfigureAwait(false);
            Task<IDisposable> front = l.AcquireAsync(Of("t", "front"), ct);
            Task<IDisposable> last = l.AcquireAsync(Of("t", "mine"), ct);
            held.Dispose();
            using (IDisposable first = await Now(front, "front").ConfigureAwait(false)) CoreAssert.Equal(0, ((ISharedLease)first).WaitedFor.Count, "the other group is told to nobody");
            using (IDisposable second = await Now(last, "last").ConfigureAwait(false)) CoreAssert.Equal("front", String.Join(",", ((ISharedLease)second).WaitedFor), "one that waited in front");

            CoreAssert.Throws<ArgumentException>(() => new ConcurrencyRequest { Group = " " }, "a blank group");
            CoreAssert.Throws<ArgumentNullException>(() => new ConcurrencyLease(() => { }, true) { WaitedFor = null! }, "null");
            CoreAssert.Throws<ArgumentException>(() => new ConcurrencyLease(() => { }, true) { WaitedFor = new string[] { null! } }, "a null id");
            CoreAssert.Equal(0, new ConcurrencyLease(() => { }).WaitedFor.Count, "default");
        }

        private static async Task ArrivalOrderAsync(CancellationToken ct)
        {
            HostConcurrencyLimiter l = new HostConcurrencyLimiter(1, 1);
            IDisposable held = await Ask(l, "a").ConfigureAwait(false);
            List<Task<IDisposable>> waiting = Enumerable.Range(0, 5).Select(i => Ask(l, "h" + i)).ToList();
            CoreAssert.Equal(5, l.Waiting, "waiting");
            foreach (Task<IDisposable> next in waiting)
            {
                CoreAssert.True(waiting.All(t => t.IsCompleted == (waiting.IndexOf(t) < waiting.IndexOf(next))), "served out of order");
                held.Dispose();
                held = await Now(next, "next waiter").ConfigureAwait(false);
            }
            held.Dispose();
            CoreAssert.Equal(0, l.Active, "active");
        }

        private static async Task FullHostAsync(CancellationToken ct)
        {
            HostConcurrencyLimiter l = new HostConcurrencyLimiter(4, 1);
            IDisposable a = await Ask(l, "a").ConfigureAwait(false);
            Task<IDisposable> second = Ask(l, "A");
            using (await Now(Ask(l, "b"), "another host").ConfigureAwait(false))
            {
                CoreAssert.True(!second.IsCompleted, "the host limit was exceeded; host keys ignore case");
                CoreAssert.Equal(1, l.ActiveOn("a"), "active on a");
            }
            a.Dispose();
            (await Now(second, "second on a").ConfigureAwait(false)).Dispose();
        }

        private static async Task ExclusiveAsync(CancellationToken ct)
        {
            HostConcurrencyLimiter l = new HostConcurrencyLimiter(8, 4);
            IDisposable first = await Ask(l, "a").ConfigureAwait(false);
            Task<IDisposable> alone = Ask(l, "a", true);
            Task<IDisposable> later = Ask(l, "a");
            CoreAssert.True(!alone.IsCompleted, "exclusive work started beside other work");
            CoreAssert.True(!later.IsCompleted, "a later request overtook the exclusive one");
            (await Now(Ask(l, "b"), "another host").ConfigureAwait(false)).Dispose();
            first.Dispose();
            IDisposable exclusive = await Now(alone, "exclusive").ConfigureAwait(false);
            CoreAssert.True(!later.IsCompleted, "work started beside exclusive work");
            exclusive.Dispose();
            (await Now(later, "later").ConfigureAwait(false)).Dispose();
        }

        private static async Task CancelAsync(CancellationToken ct)
        {
            HostConcurrencyLimiter l = new HostConcurrencyLimiter(8, 4);
            using (CancellationTokenSource cts = new CancellationTokenSource())
            using (await Ask(l, "a").ConfigureAwait(false))
            {
                Task<IDisposable> alone = Ask(l, "a", true, cts.Token);
                Task<IDisposable> behind = Ask(l, "a");
                CoreAssert.True(!behind.IsCompleted, "not queued behind the exclusive request");
                cts.Cancel();
                (await Now(behind, "request behind the canceled one").ConfigureAwait(false)).Dispose();
                bool canceled = false;
                try
                {
                    await alone.ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    canceled = true;
                }
                CoreAssert.True(canceled, "the canceled waiter got a lease");
                CoreAssert.Equal(0, l.Waiting, "waiting");
            }
            CoreAssert.Equal(0, l.Active, "active");
        }

        private static async Task LiveLimitsAsync(CancellationToken ct)
        {
            HostConcurrencyLimiter l = new HostConcurrencyLimiter(1, 1);
            IDisposable one = await Ask(l, "a").ConfigureAwait(false);
            Task<IDisposable> two = Ask(l, "a");
            l.MaxOverall = 2;
            CoreAssert.True(!two.IsCompleted, "the host limit was ignored");
            l.MaxPerHost = 2;
            IDisposable second = await Now(two, "after raising both limits").ConfigureAwait(false);
            l.MaxPerHost = 1;
            Task<IDisposable> three = Ask(l, "a");
            one.Dispose();
            CoreAssert.True(!three.IsCompleted, "the lowered limit was ignored");
            second.Dispose();
            (await Now(three, "third").ConfigureAwait(false)).Dispose();
        }

        private static async Task DoubleDisposeAsync(CancellationToken ct)
        {
            HostConcurrencyLimiter l = new HostConcurrencyLimiter(2, 2);
            IDisposable a = await Ask(l, "a").ConfigureAwait(false);
            using (await Ask(l, "a").ConfigureAwait(false))
            {
                a.Dispose();
                a.Dispose();
                CoreAssert.Equal(1, l.Active, "active");
            }
        }

        private static async Task StressAsync(CancellationToken ct)
        {
            HostConcurrencyLimiter l = new HostConcurrencyLimiter(6, 3);
            int[] active = new int[4];
            int overall = 0;
            int broken = 0;
            await Parallel.ForEachAsync(Enumerable.Range(0, 2000), new ParallelOptions { MaxDegreeOfParallelism = 32, CancellationToken = ct }, async (i, token) =>
            {
                int host = i % 4;
                bool exclusive = i % 37 == 0;
                using (CancellationTokenSource cts = new CancellationTokenSource())
                {
                    if (i % 11 == 0) cts.CancelAfter(TimeSpan.FromMilliseconds(i % 3));
                    try
                    {
                        using (await Ask(l, "h" + host, exclusive, cts.Token).ConfigureAwait(false))
                        {
                            int onHost = Interlocked.Increment(ref active[host]);
                            if (onHost > (exclusive ? 1 : 3) || Interlocked.Increment(ref overall) > 6) Interlocked.Increment(ref broken);
                            await Task.Yield();
                            Interlocked.Decrement(ref overall);
                            Interlocked.Decrement(ref active[host]);
                        }
                    }
                    catch (OperationCanceledException) when (cts.IsCancellationRequested)
                    {
                        // Part of the test: this waiter gave up.
                    }
                }
            }).ConfigureAwait(false);
            CoreAssert.Equal(0, broken, "times a limit was exceeded");
            CoreAssert.Equal(0, l.Active, "leaked leases");
            CoreAssert.Equal(0, l.Waiting, "leaked waiters");
        }
    }
}
