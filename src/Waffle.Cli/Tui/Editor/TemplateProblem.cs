namespace Waffle.Cli.Tui.Editor
{
    using System;

    /// <summary>
    /// One problem found by checking a template draft.
    /// </summary>
    public class TemplateProblem
    {
        /// <summary>
        /// Where the problem is: json, template, suite file, self-test or folder.
        /// </summary>
        public string Scope { get; set; } = "template";

        /// <summary>
        /// The message.
        /// </summary>
        public string Message { get; set; } = "";

        /// <summary>
        /// The editor line the problem most likely points at, 1-based, or 0 when unknown.
        /// </summary>
        public int Line { get; set; } = 0;

        /// <summary>
        /// The editor column, 1-based, or 0 when unknown.
        /// </summary>
        public int Column { get; set; } = 0;

        /// <summary>
        /// True when the problem stops the template from loading or passing (every scope except folder).
        /// </summary>
        public bool Blocking
        {
            get { return !String.Equals(Scope, "folder", StringComparison.Ordinal) && !String.Equals(Scope, "variety", StringComparison.Ordinal); }
        }
    }
}
