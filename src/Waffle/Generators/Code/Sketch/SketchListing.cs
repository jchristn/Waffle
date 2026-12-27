namespace Waffle.Generators.Code.Sketch
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A sketch program as shown in one language, with the shown line of every source line.
    /// </summary>
    public class SketchListing
    {
        private readonly List<int> _Sources = new List<int>();

        /// <summary>
        /// Shown lines.
        /// </summary>
        public List<string> Lines { get; } = new List<string>();

        /// <summary>
        /// Append a line.
        /// </summary>
        /// <param name="text">Line. Not null.</param>
        /// <param name="source">One-based source line, or 0 when the line exists only in this language.</param>
        public void Add(string text, int source)
        {
            ArgumentNullException.ThrowIfNull(text);
            ArgumentOutOfRangeException.ThrowIfNegative(source);
            Lines.Add(text);
            _Sources.Add(source);
        }

        /// <summary>
        /// The one-based shown line of a source line.
        /// </summary>
        /// <param name="source">One-based source line.</param>
        /// <returns>Shown line.</returns>
        /// <exception cref="ArgumentOutOfRangeException">The listing does not show that line.</exception>
        public int LineOf(int source)
        {
            int at = source < 1 ? -1 : _Sources.IndexOf(source);
            if (at < 0) throw new ArgumentOutOfRangeException(nameof(source), source, "The listing does not show that source line.");
            return at + 1;
        }
    }
}
