namespace Test.Shared.Performance
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Exceptions;
    using Waffle.Performance;

    /// <summary>
    /// Statistics and timeout suggestions against values computed by hand.
    /// </summary>
    public static class PerformanceMathTests
    {
        private const string _Suite = "PerformanceMath";

        // First output in ms, output rate (0 for unknown), then the request, inactivity and stall timeouts in seconds.
        // Each row was worked out by hand and confirmed with an independent implementation of the same formulas.
        private static readonly double[][] _Vectors = new double[][]
        {
            new double[] { 8000, 50, 136, 30, 120 },
            new double[] { 2000, 100, 64, 30, 120 },
            new double[] { 500, 0, 901, 30, 120 },
            new double[] { 0, 100, 60, 30, 120 },
            new double[] { 100, 1000, 60, 30, 120 },
            new double[] { 15000, 100, 90, 30, 120 },
            new double[] { 15001, 100, 91, 31, 120 },
            new double[] { 20000, 40, 190, 40, 120 },
            new double[] { 30001, 40, 211, 61, 122 },
            new double[] { 45000, 20, 390, 90, 180 },
            new double[] { 600000, 0, 2100, 1200, 2400 },
            new double[] { 1500500, 10, 3601, 3001, 6002 },
            new double[] { 1800000, 5, 4800, 3600, 7200 },
            new double[] { 2000000, 1, 7200, 3600, 7200 }
        };

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Performance statistics and timeout formulas", new List<TestCaseDescriptor>
            {
                Case("Statistics", "Every statistic matches a hand-computed example, in any input order", Statistics),
                Case("PercentileLimits", "p95 appears at 20 samples and p99 at 100, not one earlier", PercentileLimits),
                Case("NearestRank", "Percentiles are nearest rank and return a measured value", NearestRank),
                Case("FewSamples", "One sample has no deviation, none has only reasons", FewSamples),
                Case("BadValues", "Values that no clock can produce are rejected", BadValues),
                Case("TimeoutVectors", "Timeout suggestions match the shared vectors", TimeoutVectors),
                Case("TimeoutSettings", "Every multiplier and bound changes its own suggestion", TimeoutSettings),
                Case("TimeoutInputs", "The suggestion carries its inputs and a copy of the settings", TimeoutInputs),
                Case("TimeoutErrors", "Impossible inputs and reversed bounds are rejected", TimeoutErrors)
            });
        }

        /// <summary>
        /// Fail unless two numbers are nearly the same.
        /// </summary>
        /// <param name="expected">Expected.</param>
        /// <param name="actual">Actual, or null.</param>
        /// <param name="what">What is compared.</param>
        public static void Near(double expected, double? actual, string what)
        {
            CoreAssert.True(actual != null && Math.Abs(expected - actual.Value) < 0.000001 * Math.Max(1, Math.Abs(expected)), what + ": expected " + expected.ToString("R", CultureInfo.InvariantCulture) + " but was " + (actual == null ? "null" : actual.Value.ToString("R", CultureInfo.InvariantCulture)));
        }

        private static TestCaseDescriptor Case(string id, string name, Action body)
        {
            return new TestCaseDescriptor(_Suite, id, name, ct =>
            {
                body();
                return Task.CompletedTask;
            });
        }

        private static List<double> UpTo(int n)
        {
            return Enumerable.Range(1, n).Select(i => (double)i).ToList();
        }

        private static void Statistics()
        {
            // Sum 40, squared deviations 9+1+1+1+0+0+4+16 = 32, so the sample deviation is the root of 32/7.
            MetricStatistics s = PerformanceMath.Summarize(new double[] { 9, 2, 5, 4, 7, 4, 5, 4 }, "ms", false, null);
            CoreAssert.Equal(8, s.Count, "count");
            CoreAssert.Equal("ms", s.Unit, "unit");
            Near(2, s.Minimum, "minimum");
            Near(4.5, s.Median, "median");
            Near(5, s.Mean, "mean");
            Near(9, s.Maximum, "maximum");
            Near(2.138089935299395, s.StandardDeviation, "standard deviation");
            Near(3, PerformanceMath.Summarize(new double[] { 10, 3, 1 }, "ms", false, null).Median, "odd median");
            Near(0, PerformanceMath.Summarize(new double[] { 4, 4, 4 }, "ms", false, null).StandardDeviation, "deviation of equal values");
            CoreAssert.True(PerformanceMath.Summarize(new double[] { 1 }, "ms", true, null).Estimated && !PerformanceMath.Summarize(new double[0], "ms", true, null).Estimated, "the estimated mark");
        }

        private static void PercentileLimits()
        {
            MetricStatistics s = PerformanceMath.Summarize(UpTo(19), "ms", false, null);
            CoreAssert.True(s.P95 == null && s.P99 == null, "19 samples gave a percentile");
            CoreAssert.Equal("needs 20 samples, has 19", s.Missing["p95"], "p95 reason");
            CoreAssert.Equal("needs 100 samples, has 19", s.Missing["p99"], "p99 reason");
            s = PerformanceMath.Summarize(UpTo(20), "ms", false, null);
            Near(19, s.P95, "p95 of 20");
            CoreAssert.True(s.P99 == null && !s.Missing.ContainsKey("p95"), "20 samples");
            s = PerformanceMath.Summarize(UpTo(99), "ms", false, null);
            CoreAssert.True(s.P99 == null && s.P95 == 95, "99 samples, p95 " + s.P95);
            s = PerformanceMath.Summarize(UpTo(100), "ms", false, null);
            Near(95, s.P95, "p95 of 100");
            Near(99, s.P99, "p99 of 100");
            CoreAssert.Equal(0, s.Missing.Count, "reasons with 100 samples");
        }

        private static void NearestRank()
        {
            Near(10, PerformanceMath.Percentile(new double[] { 10, 20, 30, 40 }, 25), "25% of 4");
            Near(20, PerformanceMath.Percentile(new double[] { 10, 20, 30, 40 }, 26), "26% of 4");
            Near(40, PerformanceMath.Percentile(new double[] { 10, 20, 30, 40 }, 100), "100% of 4");
            Near(10, PerformanceMath.Percentile(new double[] { 10, 20, 30, 40 }, 1), "1% of 4");
            Near(20, PerformanceMath.Percentile(UpTo(21), 95), "95% of 21 is rank 20");
            CoreAssert.Throws<ArgumentException>(() => PerformanceMath.Percentile(new double[0], 50), "empty percentile");
            CoreAssert.Throws<ArgumentException>(() => PerformanceMath.Median(new double[0]), "empty median");
            foreach (int bad in new int[] { 0, -1, 101 }) CoreAssert.Throws<ArgumentOutOfRangeException>(() => PerformanceMath.Percentile(UpTo(5), bad), "percent " + bad);
        }

        private static void FewSamples()
        {
            MetricStatistics one = PerformanceMath.Summarize(new double[] { 7 }, "ms", false, null);
            CoreAssert.True(one.Minimum == 7 && one.Median == 7 && one.Mean == 7 && one.Maximum == 7 && one.StandardDeviation == null, "one sample");
            CoreAssert.Equal("needs 2 samples, has 1", one.Missing["standardDeviation"], "reason");
            MetricStatistics none = PerformanceMath.Summarize(new double[0], "ms", false, "streaming was off");
            CoreAssert.True(none.Count == 0 && none.Minimum == null && none.Median == null && none.Mean == null && none.Maximum == null && none.P95 == null, "no samples");
            foreach (string name in new string[] { "minimum", "median", "mean", "maximum", "standardDeviation", "p95", "p99" }) CoreAssert.Equal("streaming was off", none.Missing[name], name);
            CoreAssert.Equal("no samples", PerformanceMath.Summarize(new double[0], "ms", false, null).Missing["median"], "default reason");
        }

        private static void BadValues()
        {
            foreach (double bad in new double[] { -0.001, Double.NaN, Double.PositiveInfinity })
                CoreAssert.Throws<ArgumentOutOfRangeException>(() => PerformanceMath.Summarize(new double[] { 1, bad }, "ms", false, null), "value " + bad);
            CoreAssert.Throws<ArgumentNullException>(() => PerformanceMath.Summarize(null!, "ms", false, null), "null values");
            CoreAssert.Throws<ArgumentNullException>(() => PerformanceMath.Summarize(new double[] { 1 }, null!, false, null), "null unit");
        }

        private static void TimeoutVectors()
        {
            foreach (double[] v in _Vectors)
            {
                TimeoutSuggestion s = TimeoutAdvisor.Suggest(v[0], v[1] == 0 ? null : v[1], null);
                string got = s.RequestSeconds + "/" + s.InactivitySeconds + "/" + s.StallSeconds;
                CoreAssert.Equal(v[2] + "/" + v[3] + "/" + v[4], got, "first " + v[0] + " ms at " + v[1] + " tokens/s");
            }
            CoreAssert.Equal(TimeoutAdvisor.Suggest(500, null, null).RequestSeconds, TimeoutAdvisor.Suggest(500, 0, null).RequestSeconds, "a rate of 0 is unknown");
            CoreAssert.Equal((int?)7200, TimeoutAdvisor.Suggest(1e15, 1e-9, null).RequestSeconds, "a huge value");
        }

        private static void TimeoutSettings()
        {
            // 10 s first output and 100 tokens/s give 20 + 60 = 80, 30 and 120 by default.
            CheckSetting(s => s.FirstOutputMultiplier = 3, 90, 30, 120);
            CheckSetting(s => s.GenerationMultiplier = 2, 100, 30, 120);
            CheckSetting(s => s.AnswerTokens = 8000, 140, 30, 120);
            CheckSetting(s => s.RequestMinimumSeconds = 85, 85, 30, 120);
            CheckSetting(s => s.RequestMaximumSeconds = 70, 70, 30, 120);
            CheckSetting(s => s.InactivityMultiplier = 7, 80, 70, 140);
            CheckSetting(s => s.InactivityMinimumSeconds = 61, 80, 61, 122);
            CheckSetting(s => { s.InactivityMinimumSeconds = 5; s.InactivityMaximumSeconds = 15; }, 80, 15, 120);
            CheckSetting(s => s.StallMultiplier = 5, 80, 30, 150);
            CheckSetting(s => s.StallMinimumSeconds = 130, 80, 30, 130);
            CheckSetting(s => { s.StallMinimumSeconds = 1; s.StallMaximumSeconds = 50; }, 80, 30, 50);
            TimeoutSuggestionSettings unknown = new TimeoutSuggestionSettings { UnknownGenerationSeconds = 100 };
            CoreAssert.Equal((int?)170, TimeoutAdvisor.Suggest(10000, null, unknown).RequestSeconds, "UnknownGenerationSeconds");
        }

        private static void CheckSetting(Action<TimeoutSuggestionSettings> change, int request, int inactivity, int stall)
        {
            TimeoutSuggestionSettings settings = new TimeoutSuggestionSettings();
            change(settings);
            TimeoutSuggestion s = TimeoutAdvisor.Suggest(10000, 100, settings);
            CoreAssert.Equal(request + "/" + inactivity + "/" + stall, s.RequestSeconds + "/" + s.InactivitySeconds + "/" + s.StallSeconds, "suggestion");
        }

        private static void TimeoutInputs()
        {
            TimeoutSuggestionSettings settings = new TimeoutSuggestionSettings { AnswerTokens = 1000 };
            TimeoutSuggestion s = TimeoutAdvisor.Suggest(1234.5, 20, settings);
            settings.AnswerTokens = 5;
            CoreAssert.True(s.SlowestFirstOutputMs == 1234.5 && s.LowestOutputTokensPerSecond == 20 && s.Settings.AnswerTokens == 1000, "inputs");
            CoreAssert.True(TimeoutAdvisor.Suggest(1, 0, null).LowestOutputTokensPerSecond == null, "an unknown rate must not read as 0");
        }

        private static void TimeoutErrors()
        {
            foreach (double bad in new double[] { -1, Double.NaN, Double.PositiveInfinity })
            {
                CoreAssert.Throws<ArgumentOutOfRangeException>(() => TimeoutAdvisor.Suggest(bad, 1, null), "first " + bad);
                CoreAssert.Throws<ArgumentOutOfRangeException>(() => TimeoutAdvisor.Suggest(1, bad, null), "rate " + bad);
            }
            foreach (TimeoutSuggestionSettings reversed in new TimeoutSuggestionSettings[]
            {
                new TimeoutSuggestionSettings { RequestMinimumSeconds = 10, RequestMaximumSeconds = 9 },
                new TimeoutSuggestionSettings { InactivityMinimumSeconds = 10, InactivityMaximumSeconds = 9 },
                new TimeoutSuggestionSettings { StallMinimumSeconds = 10, StallMaximumSeconds = 9 }
            }) CoreAssert.Throws<WaffleConfigurationException>(() => TimeoutAdvisor.Suggest(1, 1, reversed), "reversed bounds");
        }
    }
}
