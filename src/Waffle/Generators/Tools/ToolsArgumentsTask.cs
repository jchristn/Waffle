namespace Waffle.Generators.Tools
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Nodes;

    /// <summary>
    /// One request of tools.arguments, built up field by field: the sentences of the user, the right arguments, and those
    /// of a model that writes numbers as text and fills in what nobody gave.
    /// </summary>
    internal sealed class ToolsArgumentsTask
    {
        private readonly List<string> _Sentences = new List<string>();

        internal string Family { get; }

        internal string Tool { get; }

        internal string Description { get; }

        // The properties and required names of the parameters, as JSON.
        internal string SchemaJson { get; }

        // Paths whose lists have no order of their own.
        internal string Unordered { get; }

        // Paths of names that a model may write with other capital letters.
        internal string Loose { get; }

        internal JsonObject Right { get; } = new JsonObject();

        internal JsonObject Presumed { get; } = new JsonObject();

        internal string Text
        {
            get { return String.Join(" ", _Sentences); }
        }

        internal ToolsArgumentsTask(string family, string tool, string description, string schemaJson, string unordered, string loose)
        {
            Family = Guard.NotBlank(family, nameof(family));
            Tool = Guard.NotBlank(tool, nameof(tool));
            Description = Guard.NotBlank(description, nameof(description));
            SchemaJson = Guard.NotBlank(schemaJson, nameof(schemaJson));
            Unordered = Guard.NotNull(unordered, nameof(unordered));
            Loose = Guard.NotNull(loose, nameof(loose));
        }

        internal void Say(string sentence)
        {
            _Sentences.Add(Guard.NotBlank(sentence, nameof(sentence)));
        }

        internal void Set(string name, JsonNode right, JsonNode presumed)
        {
            Guard.NotBlank(name, nameof(name));
            Right[name] = Guard.NotNull(right, nameof(right));
            Presumed[name] = Guard.NotNull(presumed, nameof(presumed));
        }

        // An optional argument, which the user gives with a sentence or does not mention.
        internal void Maybe(bool given, string name, JsonNode right, JsonNode presumed, string sentence)
        {
            Guard.NotBlank(name, nameof(name));
            Guard.NotNull(right, nameof(right));
            Presumed[name] = Guard.NotNull(presumed, nameof(presumed));
            if (!given) return;
            Right[name] = right;
            Say(sentence);
        }
    }
}
