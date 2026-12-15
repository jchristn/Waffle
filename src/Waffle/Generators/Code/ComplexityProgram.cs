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
        /// <summary>
        /// Shape id.
        /// </summary>
        public string Shape { get; set; } = "";

        /// <summary>
        /// Language.
        /// </summary>
        public CodeLanguageEnum Language { get; set; } = CodeLanguageEnum.Python;

        /// <summary>
        /// Source lines; one carries the comment "here".
        /// </summary>
        public List<string> Lines { get; set; } = new List<string>();

        /// <summary>
        /// Complexity class in canonical form (see ComplexityClassChecker.Classes), for example n^2.
        /// </summary>
        public string Class { get; set; } = "";

        /// <summary>
        /// The class a surface reading gives (different from Class).
        /// </summary>
        public string Naive { get; set; } = "";

        /// <summary>
        /// The call the count question is about, for example work(12).
        /// </summary>
        public string Call { get; set; } = "";

        /// <summary>
        /// How many times the marked line runs for Call.
        /// </summary>
        public long Count { get; set; } = 0;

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
