namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Reflection;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Configuration;
    using Waffle.Generators;
    using Waffle.Hashing;
    using Waffle.Reporting;
    using Waffle.Runner;

    /// <summary>
    /// Parameters and properties of the library and the runner: null everywhere it is not allowed. Calls every public
    /// method by reflection, so it needs a JIT.
    /// </summary>
    public static class LibraryGuardTests
    {
        private const string _Suite = "LibraryGuards";
        // Lists that a method only adds to.
        private static readonly string[] _Receivers = new string[] { "errors", "warnings", "problems" };
        // 0.1.0 read a null in these as empty text or skipped it, and still does. KeptAsync checks what happens.
        private static readonly string[] _Tolerant = new string[] { "VirtualFileSystem.files", "GeneratorContext.requires" };

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Checks of properties and parameters of the library and the runner", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "NullProperties", "No property that must not be null accepts null", NullPropertiesAsync),
                new TestCaseDescriptor(_Suite, "NullParameters", "No public method accepts null where it is not allowed", NullParametersAsync),
                new TestCaseDescriptor(_Suite, "NullItems", "No public method accepts a collection with a null in it", NullItemsAsync),
                new TestCaseDescriptor(_Suite, "Kept", "A null item that 0.1.0 read as empty or skipped still is", KeptAsync),
                new TestCaseDescriptor(_Suite, "PolicyLimits", "The limits of a service desk accept their range and refuse what is outside", PolicyLimitsAsync)
            });
        }

        private static Task PolicyLimitsAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Type type = typeof(WaffleEvaluator).Assembly.GetType("Waffle.Generators.Policy.PolicyTerms", true)!;
            Dictionary<string, int[]> limits = new Dictionary<string, int[]>
            {
                { "ReturnDays", new int[] { 14, 60 } }, { "HandlingFeeCents", new int[] { 0, 1000 } }, { "CancellationDays", new int[] { 6, 30 } },
                { "AddressLimitEuros", new int[] { 50, 1000 } }, { "ReplacementDays", new int[] { 60, 400 } }
            };
            PropertyInfo[] all = type.GetProperties(BindingFlags.NonPublic | BindingFlags.Instance);
            CoreAssert.Equal(limits.Count, all.Length, "limits");
            foreach (PropertyInfo p in all)
            {
                object terms = Activator.CreateInstance(type, true)!;
                foreach (int good in limits[p.Name])
                {
                    p.SetValue(terms, good);
                    CoreAssert.Equal(good, (int)p.GetValue(terms)!, p.Name);
                }
                foreach (int bad in new int[] { limits[p.Name][0] - 1, limits[p.Name][1] + 1, Int32.MinValue, Int32.MaxValue })
                {
                    TargetInvocationException ex = CoreAssert.Throws<TargetInvocationException>(() => p.SetValue(terms, bad), p.Name + " " + bad);
                    CoreAssert.True(ex.InnerException is ArgumentOutOfRangeException, p.Name + " " + bad + ": " + ex.InnerException);
                }
            }
            return Task.CompletedTask;
        }

        private static Task NullPropertiesAsync(CancellationToken token)
        {
            int library;
            int runner;
            List<string> bad = NullSweep.Properties(typeof(WaffleEvaluator).Assembly, out library);
            bad.AddRange(NullSweep.Properties(typeof(RunnerTimings).Assembly, out runner));
            CoreAssert.True(bad.Count < 1 && library > 500 && runner > 100, bad.Count + " of " + library + " and " + runner + ":\n" + String.Join("\n", bad));
            return Task.CompletedTask;
        }

        private static Task NullParametersAsync(CancellationToken token)
        {
            int library;
            int runner;
            List<string> bad = NullSweep.Parameters(typeof(WaffleEvaluator).Assembly, m => m.DeclaringType == typeof(RunProfileConverter) && m.Name == nameof(RunProfileConverter.Read), out library);
            bad.AddRange(NullSweep.Parameters(typeof(RunnerTimings).Assembly, m => false, out runner));
            CoreAssert.True(bad.Count < 1 && library > 800 && runner > 100, bad.Count + " of " + library + " and " + runner + ":\n" + String.Join("\n", bad));
            // Reflection cannot pass a reader by reference.
            RunProfileConverter converter = new RunProfileConverter();
            CoreAssert.Equal("typeToConvert", CoreAssert.Throws<ArgumentNullException>(() => Read(converter, null!, JsonSerializerOptions.Default), "no type").ParamName, "parameter");
            CoreAssert.Equal("options", CoreAssert.Throws<ArgumentNullException>(() => Read(converter, typeof(RunProfile), null!), "no options").ParamName, "parameter");
            return Task.CompletedTask;
        }

        private static Task NullItemsAsync(CancellationToken token)
        {
            int library;
            int runner;
            List<string> bad = NullSweep.Items(typeof(WaffleEvaluator).Assembly, p => Array.IndexOf(_Receivers, p.Name) >= 0 || Array.IndexOf(_Tolerant, p.Member.DeclaringType!.Name + "." + p.Name) >= 0, out library);
            bad.AddRange(NullSweep.Items(typeof(RunnerTimings).Assembly, p => false, out runner));
            CoreAssert.True(bad.Count < 1 && library > 80 && runner > 8, bad.Count + " of " + library + " and " + runner + ":\n" + String.Join("\n", bad));
            return Task.CompletedTask;
        }

        private static Task KeptAsync(CancellationToken token)
        {
            CoreAssert.Equal("", new VirtualFileSystem(new Dictionary<string, string> { ["a.txt"] = null! }).Read("a.txt"), "a file with null as its content");
            CoreAssert.Equal(1, GeneratorContext.ParseRequirements(new List<string> { null!, "multiTurn", "unknown" }).Count, "requirements with null");
            CoreAssert.Equal(Fnv1a.Combine(1, "a", ""), Fnv1a.Combine(1, "a", null), "a null part of a hash");
            CoreAssert.Equal(SeededRandom.From(1, "").NextUInt64(), SeededRandom.From(1, new string?[] { null }).NextUInt64(), "a null part of a seed");
            CoreAssert.Equal("run \"\" --api-key ***", ReportRedactor.RedactCommandLine(new string?[] { "run", null, "--api-key", null }), "a command line with null");
            CoreAssert.Equal("{\"a\":\"***\"}", ReportRedactor.ScrubJson("{\"a\":\"secret-value\"}", new string?[] { null, "", "secret-value" }), "secrets with null");
            return Task.CompletedTask;
        }

        private static void Read(RunProfileConverter converter, Type type, JsonSerializerOptions options)
        {
            Utf8JsonReader reader = new Utf8JsonReader("{}"u8);
            converter.Read(ref reader, type, options);
        }
    }
}
