namespace Waffle.Generators.Code
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A generated function for code.complexity: its source, its time complexity, the class a surface reading
    /// suggests, and how many times its marked line runs for one call.
    /// </summary>
    public class ComplexityProgram
    {
        private string _Shape = "";
        private List<string> _Lines = new List<string>();
        private string _Class = "";
        private string _Naive = "";
        private string _Call = "";
        private long _Count = 0;
        private CodeLanguageEnum _Language = CodeLanguageEnum.Python;

        /// <summary>
        /// Shape id.
        /// </summary>
        public string Shape
        {
            get { return _Shape; }
            set { _Shape = value ?? ""; }
        }

        /// <summary>
        /// Language.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not a known value.</exception>
        public CodeLanguageEnum Language
        {
            get { return _Language; }
            set { _Language = Guard.Defined(value); }
        }

        /// <summary>
        /// Source lines; one carries the comment "here".
        /// </summary>
        public List<string> Lines
        {
            get { return _Lines; }
            set { _Lines = value ?? new List<string>(); }
        }

        /// <summary>
        /// Complexity class in canonical form (see ComplexityClassChecker.Classes), for example n^2.
        /// </summary>
        public string Class
        {
            get { return _Class; }
            set { _Class = value ?? ""; }
        }

        /// <summary>
        /// The class a surface reading gives (different from Class).
        /// </summary>
        public string Naive
        {
            get { return _Naive; }
            set { _Naive = value ?? ""; }
        }

        /// <summary>
        /// The call the count question is about, for example work(12).
        /// </summary>
        public string Call
        {
            get { return _Call; }
            set { _Call = value ?? ""; }
        }

        /// <summary>
        /// How many times the marked line runs for Call.
        /// </summary>
        public long Count
        {
            get { return _Count; }
            set { _Count = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// The source as text ending with a newline.
        /// </summary>
        /// <returns>Text.</returns>
        public string Text()
        {
            return String.Join("\n", Lines) + "\n";
        }
    }
}
