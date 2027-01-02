namespace Waffle.Suites
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;
    using Waffle.Cases;

    /// <summary>
    /// One user turn of a literal multi-turn template.
    /// </summary>
    public class TemplateTurn
    {
        /// <summary>
        /// Most tool calls of the reference of a turn.
        /// </summary>
        public const int MaxToolCalls = 10000;

        private string _User = "";
        private List<ToolCallPlan>? _ReferenceToolCalls = null;
        private List<TemplateBranch>? _Branches = null;

        /// <summary>
        /// User text, with {{parameter}} placeholders.
        /// </summary>
        public string User
        {
            get { return _User; }
            set { _User = value ?? ""; }
        }

        /// <summary>
        /// Optional turn tag.
        /// </summary>
        public string? Tag { get; set; }

        /// <summary>
        /// Reply of the assistant that is fixed, with placeholders: the subject is not asked in this turn, and the text stands in the
        /// conversation as its own reply. Null (default) asks the subject. Not in the last turn, and not beside a reference.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Given { get; set; } = null;

        /// <summary>
        /// Reference response text, with placeholders.
        /// </summary>
        public string? Reference { get; set; }

        /// <summary>
        /// Tool calls that the reference makes in this turn before its final text, with placeholders. Null (default) for none.
        /// At most <see cref="MaxToolCalls"/>, without null.
        /// </summary>
        /// <exception cref="ArgumentException">Too many, or one is null.</exception>
        public List<ToolCallPlan>? ReferenceToolCalls
        {
            get { return _ReferenceToolCalls; }
            set { _ReferenceToolCalls = Guard.Items(value, MaxToolCalls); }
        }

        /// <summary>
        /// Turn hints, with placeholders.
        /// </summary>
        public Dictionary<string, string>? Hints { get; set; }

        /// <summary>
        /// Other forms of the turn, for a user who reacts to what the model did. Null (default) for a fixed turn. At most
        /// <see cref="TurnBranch.MaxBranches"/>, without null. The first turn cannot have any.
        /// </summary>
        /// <exception cref="ArgumentException">Too many, or one is null.</exception>
        public List<TemplateBranch>? Branches
        {
            get { return _Branches; }
            set { _Branches = Guard.Items(value, TurnBranch.MaxBranches); }
        }
    }
}
