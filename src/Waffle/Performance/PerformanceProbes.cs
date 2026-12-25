namespace Waffle.Performance
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// The performance probes. Their names are used in run profiles (steps.performance.probes), on the command line and
    /// in results. Thread safe.
    /// </summary>
    public static class PerformanceProbes
    {
        /// <summary>
        /// Time to response headers, first byte, first output and last output.
        /// </summary>
        public const string Latency = "latency";

        /// <summary>
        /// Output tokens per second after the first output, and end to end.
        /// </summary>
        public const string Throughput = "throughput";

        /// <summary>
        /// Latency and throughput at each input size.
        /// </summary>
        public const string InputScaling = "input-scaling";

        /// <summary>
        /// Latency, throughput and errors at each number of simultaneous requests.
        /// </summary>
        public const string Concurrency = "concurrency";

        /// <summary>
        /// The context limit the endpoint reports, compared with the configured one.
        /// </summary>
        public const string ContextWindow = "context-window";

        /// <summary>
        /// Requests that repeat a long prompt on purpose, compared with requests that do not. Runs only when asked for.
        /// </summary>
        public const string Cached = "cached";

        /// <summary>
        /// Every probe, in the order they run.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = Array.AsReadOnly(new string[] { ContextWindow, Latency, Throughput, InputScaling, Concurrency, Cached });

        /// <summary>
        /// Probes that run when none are named.
        /// </summary>
        public static IReadOnlyList<string> Default { get; } = Array.AsReadOnly(new string[] { ContextWindow, Latency, Throughput, InputScaling, Concurrency });

        /// <summary>
        /// Whether a name is a probe.
        /// </summary>
        /// <param name="name">Name, or null.</param>
        /// <returns>True for a known probe.</returns>
        public static bool IsKnown(string? name)
        {
            return name != null && All.Contains(name, StringComparer.Ordinal);
        }

        internal static string Checked(string? value, string name)
        {
            if (value == null) throw new ArgumentNullException(name);
            // Empty is the state of a result that has not been filled in.
            if (value.Length > 0 && !IsKnown(value)) throw new ArgumentException(name + " must be one of " + String.Join(", ", All) + " (was '" + value + "').", name);
            return value;
        }
    }
}
