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
        /// <summary>
        /// Shape id, for example loopMod.
        /// </summary>
        public string Shape { get; set; } = "";

        /// <summary>
        /// Language.
        /// </summary>
        public CodeLanguageEnum Language { get; set; } = CodeLanguageEnum.Python;

        /// <summary>
        /// Source lines.
        /// </summary>
        public List<string> Lines { get; set; } = new List<string>();

        /// <summary>
        /// Exactly what the program prints (one line, no trailing newline).
        /// </summary>
        public string Output { get; set; } = "";

        /// <summary>
        /// What a plausible misreading of the program gives (different from Output when valid).
        /// </summary>
        public string Misread { get; set; } = "";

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
