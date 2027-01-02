namespace Waffle.Generators.Prose
{
    using System.Collections.Generic;

    /// <summary>
    /// A statement of a reply: a sentence, a list item, a heading or a row of a table, with what stands above it.
    /// </summary>
    internal sealed class TextUnit
    {
        private readonly string _Text;
        private readonly List<string> _Above;
        private readonly List<string> _Columns;

        internal TextUnit(string text, List<string> above, List<string> columns, int previous)
        {
            _Text = Guard.NotNull(text, nameof(text));
            _Above = Guard.NoNulls(above, nameof(above));
            _Columns = Guard.NoNulls(columns, nameof(columns));
            Previous = previous < 0 ? -1 : previous;
        }

        // The statement. The cells of a row are separated by " | ".
        internal string Text
        {
            get { return _Text; }
        }

        // Headings, introducing lines and list items that it belongs to, the nearest last.
        internal List<string> Above
        {
            get { return _Above; }
        }

        // Headings of the columns for a row of a table, otherwise empty.
        internal List<string> Columns
        {
            get { return _Columns; }
        }

        // Index of the statement before it in the same paragraph or list item, or -1.
        internal int Previous { get; }
    }
}
