namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Catalog;

    /// <summary>
    /// Limits metric label values to fixed sets. Ids, model names and names from custom suites never become a label: they
    /// are given as other. Thread safe (immutable).
    /// </summary>
    public static class TelemetryLabels
    {
        /// <summary>
        /// Label for a value outside its set.
        /// </summary>
        public const string Other = "other";

        /// <summary>
        /// Label for a missing value.
        /// </summary>
        public const string None = "none";

        private static readonly HashSet<string> _Dimensions = new HashSet<string>(DimensionCatalog.Dimensions.Select(d => d.Id), StringComparer.Ordinal);
        private static readonly HashSet<string> _Providers = new HashSet<string>(StringComparer.Ordinal) { "openai", "ollama", "anthropic", "gemini", "command", "harness", "claude-code", "codex", "cursor", "opencode", "pi", "mux" };
        private static readonly HashSet<string> _Graders = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "calibration", "checker", "consistency", "constraints", "diff", "exactAnswer", "jsonSchema", "numeric", "rubric", "seededSet", "transcript", "command", "mutation", "byteComparison"
        };

        /// <summary>
        /// Label for a dimension.
        /// </summary>
        /// <param name="dimension">Dimension id or null.</param>
        /// <returns>A built-in dimension id, other or none.</returns>
        public static string Dimension(string? dimension)
        {
            return Limit(_Dimensions, dimension);
        }

        /// <summary>
        /// Label for a provider or harness.
        /// </summary>
        /// <param name="provider">Provider or null.</param>
        /// <returns>A built-in provider, other or none.</returns>
        public static string Provider(string? provider)
        {
            return Limit(_Providers, provider?.ToLowerInvariant());
        }

        /// <summary>
        /// Label for a grader.
        /// </summary>
        /// <param name="grader">Grader type or null.</param>
        /// <returns>A built-in grader type, other or none.</returns>
        public static string Grader(string? grader)
        {
            return Limit(_Graders, grader);
        }

        /// <summary>
        /// Label for an enum value: its name in lowercase.
        /// </summary>
        /// <typeparam name="T">Enum.</typeparam>
        /// <param name="value">Value or null.</param>
        /// <returns>Name, other for an unknown value, or none.</returns>
        public static string Name<T>(T? value) where T : struct, Enum
        {
            if (value == null) return None;
            return Enum.IsDefined(value.Value) ? value.Value.ToString().ToLowerInvariant() : Other;
        }

        private static string Limit(HashSet<string> set, string? value)
        {
            if (String.IsNullOrEmpty(value)) return None;
            string? known;
            return set.TryGetValue(value, out known) ? known : Other;
        }
    }
}
