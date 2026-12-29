namespace Waffle.Suites
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;

    /// <summary>
    /// Tool environment of a literal template.
    /// </summary>
    public class TemplateTools
    {
        /// <summary>
        /// Most actions of an environment.
        /// </summary>
        public const int MaxActions = 1000;

        private List<ToolAction>? _Actions = null;

        /// <summary>
        /// Standard simulated tool names.
        /// </summary>
        public List<string>? Tools { get; set; }

        /// <summary>
        /// Case-specific tools.
        /// </summary>
        public List<ToolDefinition>? CustomTools { get; set; }

        /// <summary>
        /// Path, relative to the suite file, of a JSON fixture holding a path to content map. Must stay inside the suite folder.
        /// </summary>
        public string? Fixture { get; set; }

        /// <summary>
        /// Inline files, path to content, with placeholders.
        /// </summary>
        public Dictionary<string, string>? Files { get; set; }

        /// <summary>
        /// Scripted results, with placeholders.
        /// </summary>
        public List<ScriptedToolResult>? Scripted { get; set; }

        /// <summary>
        /// Paths whose writes fail.
        /// </summary>
        public List<string>? FailWrites { get; set; }

        /// <summary>
        /// Results that depend on the files of the session and can change them, with placeholders. See <see cref="ToolAction"/>.
        /// Null (default) for none. At most <see cref="MaxActions"/>, without null.
        /// </summary>
        /// <exception cref="ArgumentException">Too many, or one is null.</exception>
        public List<ToolAction>? Actions
        {
            get { return _Actions; }
            set { _Actions = Guard.Items(value, MaxActions); }
        }
    }
}
