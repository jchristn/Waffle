namespace Waffle.Cli.Tui.Editor
{
    using System;

    /// <summary>
    /// One problem found by checking a template draft.
    /// </summary>
    public class TemplateProblem
    {
        private string _Scope = "template";
        private string _Message = "";
        private int _Line = 0;
        private int _Column = 0;

        /// <summary>
        /// Where the problem is: json, template, suite file, self-test or folder.
        /// Not null.
        /// </summary>
        public string Scope
        {
            get { return _Scope; }
            set { _Scope = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// The message.
        /// Not null.
        /// </summary>
        public string Message
        {
            get { return _Message; }
            set { _Message = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// The editor line the problem most likely points at, 1-based, or 0 when unknown.
        /// Values below 0 count as 0.
        /// </summary>
        public int Line
        {
            get { return _Line; }
            set { _Line = CliGuard.AtLeast(value, 0); }
        }

        /// <summary>
        /// The editor column, 1-based, or 0 when unknown.
        /// Values below 0 count as 0.
        /// </summary>
        public int Column
        {
            get { return _Column; }
            set { _Column = CliGuard.AtLeast(value, 0); }
        }

        /// <summary>
        /// True when the problem stops the template from loading or passing (every scope except folder).
        /// </summary>
        public bool Blocking
        {
            get { return !String.Equals(Scope, "folder", StringComparison.Ordinal) && !String.Equals(Scope, "variety", StringComparison.Ordinal); }
        }
    }
}
