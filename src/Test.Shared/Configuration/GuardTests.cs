namespace Test.Shared.Configuration
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Configuration;
    using Waffle.Hosting;
    using Waffle.Subjects;

    /// <summary>
    /// Null, range and clamp checks of settable properties and parameters.
    /// </summary>
    public static class GuardTests
    {
        private const string _Suite = "Guards";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Null, range and clamp checks", new List<TestCaseDescriptor>
            {
                Case("SettingBounds", "Every run setting accepts its limits and throws just outside them", SettingBounds),
                Case("SettingText", "Every text setting rejects blank and unknown values", SettingText),
                Case("SettingLists", "List settings reject empty lists and bad items, and copy what they are given", SettingLists),
                Case("SettingNulls", "Null clears every setting and creates no limits object", SettingNulls),
                Case("SettingTypes", "A value of the wrong type is an argument error", SettingTypes),
                Case("ProfileNulls", "Profile types reject null and blank names and unknown enum values", ProfileNulls),
                Case("RequestGuards", "SubjectRequest replaces null and rejects bad timeouts", RequestGuards),
                Case("UsageClamps", "Negative token counts from a provider become zero", UsageClamps),
                Case("MeasurementClamps", "Negative and non-finite measurements are not stored", MeasurementClamps),
                Case("HostingNulls", "Hosting types reject null and values below one", HostingNulls)
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Action body)
        {
            return new TestCaseDescriptor(_Suite, id, name, ct =>
            {
                body();
                return Task.CompletedTask;
            });
        }

        private static object Number(RunSettingDescriptor d, double value)
        {
            if (d.Name == "limits.maxCostUsd") return (decimal)value;
            if (d.Name.StartsWith("limits.", StringComparison.Ordinal)) return (long)value;
            return d.Type == SettingValueTypeEnum.Integer ? (int)value : (object)value;
        }

        private static void SettingBounds()
        {
            int tested = 0;
            foreach (RunSettingDescriptor d in RunSettingCatalog.All)
            {
                if (d.Type != SettingValueTypeEnum.Integer && d.Type != SettingValueTypeEnum.Number) continue;
                CoreAssert.True(d.Minimum != null && d.Maximum != null, d.Name + " has no range");
                RunSettings s = new RunSettings();
                foreach (double good in new double[] { d.Minimum!.Value, d.Maximum!.Value })
                {
                    object value = Number(d, good);
                    d.Set(s, value);
                    CoreAssert.Equal(value, d.Get(s)!, d.Name);
                }
                double step = d.Type == SettingValueTypeEnum.Integer || d.Name.StartsWith("limits.", StringComparison.Ordinal) ? 1 : 0.001;
                List<double> bad = new List<double> { d.Minimum.Value - step, -5 };
                if (d.Maximum.Value < Int32.MaxValue) bad.Add(d.Maximum.Value + step);
                foreach (double b in bad)
                {
                    object before = d.Get(s)!;
                    CoreAssert.Throws<ArgumentOutOfRangeException>(() => d.Set(s, Number(d, b)), d.Name + " = " + b);
                    CoreAssert.Equal(before, d.Get(s)!, d.Name + " after a rejected value");
                }
                if (d.Type == SettingValueTypeEnum.Number && d.Name != "limits.maxCostUsd")
                    foreach (double b in new double[] { Double.NaN, Double.PositiveInfinity, Double.NegativeInfinity })
                        CoreAssert.Throws<ArgumentOutOfRangeException>(() => d.Set(s, b), d.Name + " = " + b);
                tested++;
            }
            CoreAssert.True(tested > 25, "only " + tested + " numeric settings tested");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new RunSettings { Votes = 2 }, "even votes");
        }

        private static void SettingText()
        {
            foreach (RunSettingDescriptor d in RunSettingCatalog.All)
            {
                if (d.Type != SettingValueTypeEnum.Text) continue;
                RunSettings s = new RunSettings();
                foreach (string bad in new string[] { "", "  " }) CoreAssert.Throws<ArgumentOutOfRangeException>(() => d.Set(s, bad), d.Name + " blank");
                if (d.AllowedValues.Count > 0) CoreAssert.Throws<ArgumentOutOfRangeException>(() => d.Set(s, "nonsense"), d.Name + " unknown");
                foreach (string good in d.AllowedValues)
                {
                    d.Set(s, good);
                    CoreAssert.Equal<object>(good, d.Get(s)!, d.Name);
                }
            }
        }

        private static void SettingLists()
        {
            RunSettings s = new RunSettings();
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => s.InputTokens = new List<int>(), "empty list");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => s.InputTokens = new List<int> { 10, 0 }, "zero item");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => s.ConcurrencyLevels = new List<int> { 1025 }, "large item");
            List<int> mine = new List<int> { 1, 2 };
            s.ConcurrencyLevels = mine;
            mine.Add(-1);
            CoreAssert.Equal(2, s.ConcurrencyLevels!.Count, "the setting kept its own copy");
        }

        private static void SettingNulls()
        {
            RunSettings s = new RunSettings();
            foreach (RunSettingDescriptor d in RunSettingCatalog.All)
            {
                d.Set(s, null);
                CoreAssert.True(d.Get(s) == null, d.Name + " is not null");
                CoreAssert.Throws<ArgumentNullException>(() => d.Get(null!), "Get null");
                CoreAssert.Throws<ArgumentNullException>(() => d.Set(null!, null), "Set null");
            }
            CoreAssert.True(s.Limits == null, "clearing a limit created a limits object");
        }

        private static void SettingTypes()
        {
            RunSettingDescriptor trials = RunSettingCatalog.Find("trials")!;
            CoreAssert.Throws<ArgumentException>(() => trials.Set(new RunSettings(), "three"), "text for a number");
            CoreAssert.True(RunSettingCatalog.Find(null) == null && RunSettingCatalog.Find("nope") == null, "unknown names give null");
        }

        private static void ProfileNulls()
        {
            RunProfile p = new RunProfile();
            CoreAssert.Throws<ArgumentNullException>(() => p.Name = null!, "null name");
            CoreAssert.Throws<ArgumentException>(() => p.Name = " ", "blank name");
            CoreAssert.Throws<ArgumentException>(() => p.SchemaVersion = "2.0", "schema version");
            CoreAssert.Throws<ArgumentNullException>(() => p.Defaults = null!, "null defaults");
            CoreAssert.Throws<ArgumentNullException>(() => p.Steps = null!, "null steps");
            CoreAssert.Throws<ArgumentException>(() => p.Selection = new List<string> { null! }, "null selection item");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => p.Step((RunStepEnum)99), "unknown step");
            StepProfile step = new StepProfile();
            CoreAssert.Throws<ArgumentNullException>(() => step.Settings = null!, "null step settings");
            CoreAssert.Throws<ArgumentNullException>(() => step.Scopes = null!, "null scopes");
            CoreAssert.Throws<ArgumentNullException>(() => step.For(SettingScopeEnum.Dimension, null!), "null scope name");
            CoreAssert.Throws<ArgumentException>(() => step.For(SettingScopeEnum.Dimension, ""), "blank scope name");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => step.For((SettingScopeEnum)99, "x"), "unknown scope");
            CoreAssert.Throws<ArgumentNullException>(() => new SettingScopeRef(SettingScopeEnum.Pack, null!), "null scope reference");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => RunProfileResolver.Resolve(null, null, (RunStepEnum)99, null), "unknown resolve step");

            // Null entries put directly into the dictionaries must not break reading or writing.
            p.Name = "holes";
            p.Steps[RunStepEnum.Behavior] = null!;
            StepProfile holes = p.Step(RunStepEnum.Judging);
            holes.Scopes[SettingScopeEnum.Dimension] = null!;
            holes.Scopes[SettingScopeEnum.Template] = new Dictionary<string, RunSettings> { { "a.b", null! } };
            RunProfileJson.Parse(RunProfileJson.Serialize(p));
            RunProfileResolver.Resolve(p, null, RunStepEnum.Behavior, RunProfileResolver.CaseScopes("a", "a.b", "a.b.c"));
            RunProfileResolver.Resolve(p, null, RunStepEnum.Judging, RunProfileResolver.CaseScopes("a", "a.b", "a.b"));
        }

        private static void RequestGuards()
        {
            SubjectRequest r = new SubjectRequest { Messages = null!, Tools = null!, Sampling = null! };
            CoreAssert.True(r.Messages != null && r.Tools != null && r.Sampling != null, "null was stored");
            foreach (int bad in new int[] { Int32.MinValue, -1, 0, 7201 })
            {
                CoreAssert.Throws<ArgumentOutOfRangeException>(() => r.AttemptTimeoutSeconds = bad, "attempt " + bad);
                CoreAssert.Throws<ArgumentOutOfRangeException>(() => r.FirstOutputTimeoutSeconds = bad, "first output " + bad);
                CoreAssert.Throws<ArgumentOutOfRangeException>(() => r.IdleTimeoutSeconds = bad, "idle " + bad);
            }
            r.AttemptTimeoutSeconds = 7200;
            r.IdleTimeoutSeconds = 1;
            r.FirstOutputTimeoutSeconds = null;
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => r.Streaming = (StreamingModeEnum)9, "streaming mode");
            SubjectSpec spec = new SubjectSpec { Headers = null!, HarnessArgs = null!, Access = null!, Model = null! };
            CoreAssert.True(spec.Headers != null && spec.HarnessArgs != null && spec.Access == "api" && spec.Model == "", "null was stored in the spec");
        }

        private static void UsageClamps()
        {
            TokenUsage u = new TokenUsage { InputTokens = -5, OutputTokens = Int64.MinValue, CachedInputTokens = -1, CacheWriteTokens = null, ReasoningTokens = 7 };
            CoreAssert.Equal(0L, u.InputTokens, "input");
            CoreAssert.Equal(0L, u.OutputTokens, "output");
            CoreAssert.Equal<long?>(0, u.CachedInputTokens, "cached");
            CoreAssert.Equal<long?>(null, u.CacheWriteTokens, "cache write");
            CoreAssert.Equal<long?>(7, u.ReasoningTokens, "reasoning");
            CoreAssert.Equal(0, new SubjectResponse { MalformedToolCalls = -3 }.MalformedToolCalls, "malformed calls");
        }

        private static void MeasurementClamps()
        {
            SubjectExchange e = new SubjectExchange { TotalMs = -1, HeadersMs = Double.NaN, FirstOutputMs = -2, OutputParts = -1, RequestBytes = -1, ResponseBytes = 5, ResponseHeaders = null! };
            CoreAssert.Equal(0.0, e.TotalMs, "total");
            CoreAssert.Equal<double?>(null, e.HeadersMs, "not a number means not measured");
            CoreAssert.Equal<double?>(0, e.FirstOutputMs, "first output");
            CoreAssert.Equal(0, e.OutputParts, "parts");
            CoreAssert.Equal(0L, e.RequestBytes, "request bytes");
            CoreAssert.Equal(5L, e.ResponseBytes, "response bytes");
            CoreAssert.True(e.ResponseHeaders != null, "null headers were stored");
            CoreAssert.Equal(0.0, new StreamPart { OffsetMs = Double.PositiveInfinity }.OffsetMs, "offset");
        }

        private static void HostingNulls()
        {
            ConcurrencyRequest r = new ConcurrencyRequest();
            CoreAssert.Throws<ArgumentNullException>(() => r.Host = null!, "host");
            CoreAssert.Throws<ArgumentNullException>(() => r.Labels = null!, "labels");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => r.Purpose = (RequestPurposeEnum)50, "purpose");
            CoreAssert.Throws<ArgumentNullException>(() => ConcurrencyRequest.HostOf(null, null!), "fallback");
            CoreAssert.Throws<ArgumentNullException>(() => new HandlerTransport(null!), "handler");
            CoreAssert.Throws<ArgumentNullException>(() => SharedHttpTransport.Instance.GetHandler(null!), "endpoint");
            CoreAssert.Throws<ArgumentNullException>(() => new ConcurrencyLease(null!), "release");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new HostConcurrencyLimiter(0, 1), "overall");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new HostConcurrencyLimiter(1, 0), "per host");
            HostConcurrencyLimiter l = new HostConcurrencyLimiter(1, 1);
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => l.MaxOverall = 0, "overall setter");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => l.MaxPerHost = -1, "per host setter");
        }
    }
}
