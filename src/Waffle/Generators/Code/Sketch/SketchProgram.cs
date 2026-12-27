namespace Waffle.Generators.Code.Sketch
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// A generated program: source lines in a small subset of Python that can also be shown as JavaScript and run in
    /// C#. What the shown program returns is computed from the same lines that are shown. Thread safe (immutable).
    /// </summary>
    public class SketchProgram
    {
        private readonly List<string> _Lines;
        private readonly List<SketchNode> _Functions;

        /// <summary>
        /// Source lines.
        /// </summary>
        public IReadOnlyList<string> Lines
        {
            get { return _Lines; }
        }

        /// <summary>
        /// Instantiate from source lines.
        /// </summary>
        /// <param name="lines">Source lines. Not null.</param>
        /// <exception cref="SketchException">The source is outside the subset.</exception>
        public SketchProgram(IEnumerable<string> lines)
        {
            _Lines = Guard.NoNulls(lines, nameof(lines)).ToList();
            _Functions = SketchParser.Parse(_Lines);
        }

        /// <summary>
        /// Instantiate from source text.
        /// </summary>
        /// <param name="source">Source text. Not null.</param>
        /// <returns>Program.</returns>
        /// <exception cref="SketchException">The source is outside the subset.</exception>
        public static SketchProgram FromText(string source)
        {
            ArgumentNullException.ThrowIfNull(source);
            // A checkout with CRLF must not change what is generated.
            return new SketchProgram(source.Split('\n').Select(l => l.TrimEnd('\r')));
        }

        /// <summary>
        /// The program with one line replaced.
        /// </summary>
        /// <param name="edit">Edit. Not null.</param>
        /// <returns>New program.</returns>
        /// <exception cref="ArgumentOutOfRangeException">The program does not have that line.</exception>
        public SketchProgram With(SketchEdit edit)
        {
            ArgumentNullException.ThrowIfNull(edit);
            if (edit.Line > _Lines.Count) throw new ArgumentOutOfRangeException(nameof(edit), edit.Line, "The program has " + _Lines.Count + " lines.");
            List<string> lines = new List<string>(_Lines);
            string old = lines[edit.Line - 1];
            lines[edit.Line - 1] = old.Substring(0, old.Length - old.TrimStart().Length) + edit.Text;
            return new SketchProgram(lines);
        }

        /// <summary>
        /// The program with lines inserted after a line.
        /// </summary>
        /// <param name="line">One-based line, or 0 for the start.</param>
        /// <param name="added">Lines with their indentation. Not null.</param>
        /// <returns>New program.</returns>
        /// <exception cref="ArgumentOutOfRangeException">The program does not have that line.</exception>
        public SketchProgram Insert(int line, params string[] added)
        {
            Guard.NoNulls(added, nameof(added));
            if (line < 0 || line > _Lines.Count) throw new ArgumentOutOfRangeException(nameof(line), line, "The program has " + _Lines.Count + " lines.");
            List<string> lines = new List<string>(_Lines);
            lines.InsertRange(line, added);
            return new SketchProgram(lines);
        }

        /// <summary>
        /// The program as shown in a language.
        /// </summary>
        /// <param name="language">Language.</param>
        /// <returns>Listing.</returns>
        public SketchListing Listing(CodeLanguageEnum language)
        {
            Guard.Defined(language, nameof(language));
            if (language == CodeLanguageEnum.JavaScript) return SketchScript.Write(_Functions);
            SketchListing ret = new SketchListing();
            for (int i = 0; i < _Lines.Count; i++) ret.Add(_Lines[i], i + 1);
            return ret;
        }

        /// <summary>
        /// Run a function.
        /// </summary>
        /// <param name="name">Function name. Not null.</param>
        /// <param name="arguments">Arguments: long, string or lists (List of object) of them. Not null.</param>
        /// <returns>Value: long, string, bool, a list, or null when the function returns nothing.</returns>
        /// <exception cref="SketchException">The run fails, takes too long, or does something that Python and JavaScript would not do alike.</exception>
        public object? Run(string name, params object[] arguments)
        {
            ArgumentNullException.ThrowIfNull(name);
            Guard.NoNulls(arguments, nameof(arguments));
            return new SketchRunner(_Functions).Run(name, arguments);
        }

        /// <summary>
        /// Run a function that should return a whole number.
        /// </summary>
        /// <param name="name">Function name. Not null.</param>
        /// <param name="arguments">Arguments. Not null.</param>
        /// <returns>The number, or null when the run fails or returns something else.</returns>
        public long? Number(string name, params object[] arguments)
        {
            try
            {
                return Run(name, arguments) is long n ? n : (long?)null;
            }
            catch (SketchException)
            {
                return null;
            }
        }
    }
}
