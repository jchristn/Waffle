namespace Waffle.Generators.Code
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A generated program for code.trace: its source lines, what it prints, and what a plausible misreading
    /// prints.
    /// </summary>
    public class CodeSnippet
    {
        private string _Shape = "";
        private List<string> _Lines = new List<string>();
        private string _Output = "";
        private string _Misread = "";
        private CodeLanguageEnum _Language = CodeLanguageEnum.Python;

        /// <summary>
        /// Shape id, for example loopMod.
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
        /// Source lines.
        /// </summary>
        public List<string> Lines
        {
            get { return _Lines; }
            set { _Lines = value ?? new List<string>(); }
        }

        /// <summary>
        /// Exactly what the program prints (one line, no trailing newline).
        /// </summary>
        public string Output
        {
            get { return _Output; }
            set { _Output = value ?? ""; }
        }

        /// <summary>
        /// What a plausible misreading of the program gives (different from Output when valid).
        /// </summary>
        public string Misread
        {
            get { return _Misread; }
            set { _Misread = value ?? ""; }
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
