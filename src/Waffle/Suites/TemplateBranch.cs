namespace Waffle.Suites
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;

    /// <summary>
    /// Another form of a user turn of a literal template. It is used when every condition that it sets holds after the turn before. See
    /// <see cref="TurnBranch"/>.
    /// </summary>
    public class TemplateBranch
    {
        private string _Id = "";
        private string _User = "";
        private List<string>? _Called = null;
        private List<ToolRule>? _Rules = null;
        private List<string>? _Said = null;
        private List<ToolCallPlan>? _ReferenceToolCalls = null;

        /// <summary>
        /// Name of the branch, unique in its turn. Null becomes empty, which is refused when the case is made.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// Holds when one of these tools was called without an error since the last message of the user. Null (default) for no condition.
        /// </summary>
        /// <exception cref="ArgumentException">A name is null.</exception>
        public List<string>? Called
        {
            get { return _Called; }
            set { _Called = value == null ? null : Guard.NoNulls(value); }
        }

        /// <summary>
        /// Holds when the files meet all of these rules, with placeholders. Null (default) for no condition.
        /// </summary>
        /// <exception cref="ArgumentException">A rule is null.</exception>
        public List<ToolRule>? Rules
        {
            get { return _Rules; }
            set { _Rules = value == null ? null : Guard.NoNulls(value); }
        }

        /// <summary>
        /// Holds when the last reply contains one of these keywords, with placeholders. Null (default) for no condition.
        /// </summary>
        /// <exception cref="ArgumentException">A keyword is null.</exception>
        public List<string>? Said
        {
            get { return _Said; }
            set { _Said = value == null ? null : Guard.NoNulls(value); }
        }

        /// <summary>
        /// User text, with placeholders.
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
        /// Reference response text of this branch, with placeholders.
        /// </summary>
        public string? Reference { get; set; }

        /// <summary>
        /// Tool calls that the reference makes in this branch before its final text, with placeholders. Null (default) for none. At most
        /// <see cref="TemplateTurn.MaxToolCalls"/>, without null.
        /// </summary>
        /// <exception cref="ArgumentException">Too many, or one is null.</exception>
        public List<ToolCallPlan>? ReferenceToolCalls
        {
            get { return _ReferenceToolCalls; }
            set { _ReferenceToolCalls = Guard.Items(value, TemplateTurn.MaxToolCalls); }
        }

        /// <summary>
        /// Turn hints, with placeholders.
        /// </summary>
        public Dictionary<string, string>? Hints { get; set; }
    }
}
