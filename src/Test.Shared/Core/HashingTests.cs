namespace Test.Shared.Core
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Waffle.Hashing;

    /// <summary>
    /// FNV-1a and seeded random cases.
    /// </summary>
    public static class HashingTests
    {
        private const string _Suite = "Hashing";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Hashing and seeded random", new List<TestCaseDescriptor>
            {
                Case("FnvReferenceVectors", "FNV-1a 64 matches reference vectors", ct =>
                {
                    CoreAssert.Equal(0xcbf29ce484222325UL, Fnv1a.Hash64(""), "FNV-1a of empty string");
                    CoreAssert.Equal(0xaf63dc4c8601ec8cUL, Fnv1a.Hash64("a"), "FNV-1a of 'a'");
                    CoreAssert.Equal(0x85944171f73967e8UL, Fnv1a.Hash64("foobar"), "FNV-1a of 'foobar'");
                    return Task.CompletedTask;
                }),
                Case("CombineSeparatesParts", "Combine distinguishes part boundaries", ct =>
                {
                    CoreAssert.True(Fnv1a.Combine(1, "ab", "c") != Fnv1a.Combine(1, "a", "bc"), "part boundaries must change the hash");
                    CoreAssert.True(Fnv1a.Combine(1, "a") != Fnv1a.Combine(2, "a"), "seed must change the hash");
                    return Task.CompletedTask;
                }),
                Case("SeededRandomReproducible", "Same seed gives the same sequence; different seeds differ", ct =>
                {
                    SeededRandom a = SeededRandom.From(42, "x");
                    SeededRandom b = SeededRandom.From(42, "x");
                    SeededRandom c = SeededRandom.From(43, "x");
                    List<int> sa = Enumerable.Range(0, 50).Select(i => a.Next(1000)).ToList();
                    List<int> sb = Enumerable.Range(0, 50).Select(i => b.Next(1000)).ToList();
                    List<int> sc = Enumerable.Range(0, 50).Select(i => c.Next(1000)).ToList();
                    CoreAssert.True(sa.SequenceEqual(sb), "same seed must give the same sequence");
                    CoreAssert.True(!sa.SequenceEqual(sc), "different seeds must differ");
                    return Task.CompletedTask;
                }),
                Case("SeededRandomFixedValues", "SplitMix64 output is fixed across platforms", ct =>
                {
                    SeededRandom r = new SeededRandom(0);
                    CoreAssert.Equal(0xe220a8397b1dcdafUL, r.NextUInt64(), "first SplitMix64 value for seed 0");
                    CoreAssert.Equal(0x6e789e6aa1b965f4UL, r.NextUInt64(), "second SplitMix64 value for seed 0");
                    return Task.CompletedTask;
                }),
                Case("RangeAndSample", "Range stays in bounds; Sample returns distinct items", ct =>
                {
                    SeededRandom r = new SeededRandom(7);
                    for (int i = 0; i < 1000; i++)
                    {
                        int v = r.Range(3, 9);
                        CoreAssert.True(v >= 3 && v <= 9, "range value " + v + " out of bounds");
                    }
                    List<int> items = Enumerable.Range(0, 20).ToList();
                    List<int> sample = r.Sample(items, 10);
                    CoreAssert.Equal(10, sample.Distinct().Count(), "distinct sample size");
                    return Task.CompletedTask;
                }),
                Case("WideRange", "Range covers every whole number and gives the values it always gave", ct =>
                {
                    SeededRandom wide = new SeededRandom(7);
                    List<int> values = Enumerable.Range(0, 200).Select(i => wide.Range(Int32.MinValue, Int32.MaxValue)).ToList();
                    CoreAssert.True(values.Any(v => v < -1000000000) && values.Any(v => v > 1000000000), "both ends");
                    SeededRandom range = new SeededRandom(7);
                    SeededRandom next = new SeededRandom(7);
                    for (int i = 0; i < 200; i++) CoreAssert.Equal(-5 + next.Next(1000), range.Range(-5, 994), "the same value as before");
                    CoreAssert.Equal(Int32.MaxValue, range.Range(Int32.MaxValue, Int32.MaxValue), "one value");
                    CoreAssert.Throws<ArgumentOutOfRangeException>(() => range.Range(1, 0), "a range the wrong way round");
                    return Task.CompletedTask;
                })
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> run)
        {
            return new TestCaseDescriptor(_Suite, id, name, run);
        }
    }
}
