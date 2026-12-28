namespace Waffle.Generators.Code
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// One function of the longer programs of code.bug: what it must do, its source, and mistakes that break that sentence. Thread safe (immutable).
    /// </summary>
    public class CodeBugPart
    {
        /// <summary>
        /// Function name.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// What the function must do.
        /// </summary>
        public string Purpose { get; }

        /// <summary>
        /// Source lines of the function, and of a function that only it calls.
        /// </summary>
        public IReadOnlyList<string> Lines { get; }

        /// <summary>
        /// Mistakes: the text to replace, the text in its place, and the accepted categories, separated by commas.
        /// </summary>
        public IReadOnlyList<string[]> Slips { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="name">Function name. Not null.</param>
        /// <param name="purpose">What the function must do. Not null.</param>
        /// <param name="source">Source text. Not null.</param>
        /// <param name="slips">Mistakes. Not null.</param>
        public CodeBugPart(string name, string purpose, string source, params string[][] slips)
        {
            ArgumentNullException.ThrowIfNull(name);
            ArgumentNullException.ThrowIfNull(purpose);
            ArgumentNullException.ThrowIfNull(source);
            Guard.NoNulls(slips, nameof(slips));
            Name = name;
            Purpose = purpose;
            Lines = source.Split('\n').Select(l => l.TrimEnd('\r')).ToList();
            Slips = slips.ToList();
        }
    }
}
