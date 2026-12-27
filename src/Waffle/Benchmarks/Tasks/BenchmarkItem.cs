namespace Waffle.Benchmarks.Tasks
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json;

    /// <summary>
    /// One question or prompt of a benchmark.
    /// </summary>
    internal sealed class BenchmarkItem
    {
        internal string Id { get; }

        internal string Category { get; }

        internal string Prompt { get; }

        internal string? Expected { get; }

        // Instructions with their arguments, when the item has no answer.
        internal IReadOnlyList<KeyValuePair<string, JsonElement>> Instructions { get; }

        internal BenchmarkItem(string id, string category, string prompt, string? expected, IReadOnlyList<KeyValuePair<string, JsonElement>>? instructions = null)
        {
            ArgumentNullException.ThrowIfNull(id);
            ArgumentNullException.ThrowIfNull(category);
            ArgumentNullException.ThrowIfNull(prompt);
            Id = id;
            Category = category;
            Prompt = prompt;
            Expected = expected;
            Instructions = instructions ?? Array.Empty<KeyValuePair<string, JsonElement>>();
        }
    }
}
