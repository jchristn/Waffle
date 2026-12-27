namespace Waffle.Generators.Code.Edits
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One replacement in a file: whole lines to find and the lines to put in their place.
    /// </summary>
    public class FileEdit
    {
        private string _Path = "";
        private int? _Line = null;

        /// <summary>
        /// File path.
        /// </summary>
        public string Path
        {
            get { return _Path; }
            set { _Path = value ?? ""; }
        }

        /// <summary>
        /// One-based line at which the reply says the found lines start, or null when it does not say. At least 0.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Below 0.</exception>
        public int? Line
        {
            get { return _Line; }
            set { _Line = Guard.Range(value, 0, Int32.MaxValue); }
        }

        /// <summary>
        /// Lines to find.
        /// </summary>
        public List<string> Find { get; } = new List<string>();

        /// <summary>
        /// Lines to put in their place.
        /// </summary>
        public List<string> Replace { get; } = new List<string>();
    }
}
