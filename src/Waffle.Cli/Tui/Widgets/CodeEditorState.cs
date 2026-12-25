namespace Waffle.Cli.Tui.Widgets
{
    using System;

    /// <summary>
    /// A saved state of a <see cref="CodeEditor"/>, for undo and redo.
    /// </summary>
    public class CodeEditorState
    {
        private string _Text = "";
        private int _Row = 0;
        private int _Column = 0;

        /// <summary>
        /// The text.
        /// Not null.
        /// </summary>
        public string Text
        {
            get { return _Text; }
            set { _Text = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Caret line, 0-based.
        /// Values below 0 count as 0.
        /// </summary>
        public int Row
        {
            get { return _Row; }
            set { _Row = CliGuard.AtLeast(value, 0); }
        }

        /// <summary>
        /// Caret character index in the line.
        /// Values below 0 count as 0.
        /// </summary>
        public int Column
        {
            get { return _Column; }
            set { _Column = CliGuard.AtLeast(value, 0); }
        }
    }
}
