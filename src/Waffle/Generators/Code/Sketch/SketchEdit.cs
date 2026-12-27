namespace Waffle.Generators.Code.Sketch
{
    using System;

    /// <summary>
    /// The replacement of one source line, without its indentation. Thread safe (immutable).
    /// </summary>
    public class SketchEdit
    {
        /// <summary>
        /// One-based source line.
        /// </summary>
        public int Line { get; }

        /// <summary>
        /// New text of the line. The indentation stays.
        /// </summary>
        public string Text { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="line">One-based source line.</param>
        /// <param name="text">New text without indentation. Not null.</param>
        public SketchEdit(int line, string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            ArgumentOutOfRangeException.ThrowIfLessThan(line, 1);
            Line = line;
            Text = text;
        }
    }
}
