namespace Waffle.Benchmarks.Tasks
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json;
    using Waffle.Cases;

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

        // Tools that the model can call.
        internal IReadOnlyList<ToolDefinition> Tools { get; }

        // What the scoring needs beside the expected answer.
        internal JsonElement? Key { get; }

        internal BenchmarkItem(string id, string category, string prompt, string? expected, IReadOnlyList<KeyValuePair<string, JsonElement>>? instructions = null, IReadOnlyList<ToolDefinition>? tools = null, JsonElement? key = null)
        {
            ArgumentNullException.ThrowIfNull(id);
            ArgumentNullException.ThrowIfNull(category);
            ArgumentNullException.ThrowIfNull(prompt);
            Id = id;
            Category = category;
            Prompt = prompt;
            Expected = expected;
            Instructions = instructions ?? Array.Empty<KeyValuePair<string, JsonElement>>();
            Tools = tools ?? Array.Empty<ToolDefinition>();
            Key = key;
        }
    }
}
