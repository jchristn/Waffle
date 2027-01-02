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
        private Func<string, string> _Shown = v => v;
        private Func<string, string> _Checked = v => ValueFinder.Name(v);
        private Func<string, string> _Starts = v => v;
        private Func<string, string, string> _Changes = (a, b) => a + b;
        private Func<string, string, string> _Proposal = (a, b) => a + b;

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
        internal Func<string, string> Shown
        {
            get { return _Shown; }
            set { _Shown = Guard.NotNull(value); }
        }

        // Writes a value for the statedFact checker.
        internal Func<string, string> Checked
        {
            get { return _Checked; }
            set { _Checked = Guard.NotNull(value); }
        }

        // Log lines: the first value, a change from one value to the next, and a proposal that was not taken.
        internal Func<string, string> Starts
        {
            get { return _Starts; }
            set { _Starts = Guard.NotNull(value); }
        }

        internal Func<string, string, string> Changes
        {
            get { return _Changes; }
            set { _Changes = Guard.NotNull(value); }
        }

        // Whether the log can hold a proposal for it.
        internal bool CanPropose { get; set; } = true;

        internal Func<string, string, string> Proposal
        {
            get { return _Proposal; }
            set { _Proposal = Guard.NotNull(value); }
        }
    }
}
