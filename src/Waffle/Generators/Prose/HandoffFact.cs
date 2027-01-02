namespace Waffle.Generators.Prose
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Something that a handoff note has to give as it is now, with the values that it had before.
    /// </summary>
    internal sealed class HandoffFact
    {
        private readonly List<string> _Values = new List<string>();

        internal HandoffFact(string id, string label, string topic)
        {
            Id = Guard.NotBlank(id, nameof(id));
            Label = Guard.NotBlank(label, nameof(label));
            Topic = Guard.NotBlank(topic, nameof(topic));
        }

        internal string Id { get; }

        // How the prompt calls it, as in "the working branch".
        internal string Label { get; }

        // Keywords of a statement about it.
        internal string Topic { get; }

        // Its values in the order of the log. The last one holds.
        internal List<string> Values
        {
            get { return _Values; }
        }

        // A value that was proposed and not taken, or null.
        internal string? Rejected { get; set; }

        internal string Present
        {
            get { return _Values.Count < 1 ? "" : _Values[_Values.Count - 1]; }
        }

        // Writes a value as the log does.
        internal Func<string, string> Shown { get; set; } = v => v;

        // Writes a value for the statedFact checker.
        internal Func<string, string> Checked { get; set; } = v => ValueFinder.Name(v);

        // Log lines: the first value, a change from one value to the next, and a proposal that was not taken.
        internal Func<string, string> Starts { get; set; } = v => v;

        internal Func<string, string, string> Changes { get; set; } = (a, b) => a + b;

        // Whether the log can hold a proposal for it.
        internal bool CanPropose { get; set; } = true;

        internal Func<string, string, string> Proposal { get; set; } = (a, b) => a + b;
    }
}
