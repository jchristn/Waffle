namespace Waffle.Cli.Tui.Widgets
{
    using System;

    /// <summary>
    /// A saved state of a <see cref="CodeEditor"/>, for undo and redo.
    /// </summary>
    public class CodeEditorState
    {
        /// <summary>
        /// The text.
        /// </summary>
        public string Text { get; set; } = "";

        /// <summary>
        /// Caret line, 0-based.
        /// </summary>
        public int Row { get; set; } = 0;

        /// <summary>
        /// Caret character index in the line.
        /// </summary>
        public int Column { get; set; } = 0;
    }
}
