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
