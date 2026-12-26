namespace Waffle.Generators.Code
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using Waffle.Hashing;

    /// <summary>
    /// Text helpers shared by the code generators: language names, fences, identifiers and literals.
    /// </summary>
    public static class CodeText
    {
        /// <summary>
        /// The display name of a language.
        /// </summary>
        /// <param name="language">Language.</param>
        /// <returns>Python or JavaScript.</returns>
        public static string LanguageName(CodeLanguageEnum language)
        {
            Guard.Defined(language, nameof(language));
            return language == CodeLanguageEnum.Python ? "Python" : "JavaScript";
        }

        /// <summary>
        /// The code fence info string of a language.
        /// </summary>
        /// <param name="language">Language.</param>
        /// <returns>python or javascript.</returns>
        public static string FenceTag(CodeLanguageEnum language)
        {
            Guard.Defined(language, nameof(language));
            return language == CodeLanguageEnum.Python ? "python" : "javascript";
        }

        /// <summary>
        /// Wrap code in a fenced block.
        /// </summary>
        /// <param name="language">Language.</param>
        /// <param name="code">Code, ending with a newline.</param>
        /// <returns>Fenced block.</returns>
        public static string Fence(CodeLanguageEnum language, string code)
        {
            ArgumentNullException.ThrowIfNull(code);
            Guard.Defined(language, nameof(language));
            return "```" + FenceTag(language) + "\n" + code + "```";
        }

        /// <summary>
        /// A seeded language: Python or JavaScript with equal probability.
        /// </summary>
        /// <param name="random">Seeded random.</param>
        /// <returns>Language.</returns>
        public static CodeLanguageEnum PickLanguage(SeededRandom random)
        {
            ArgumentNullException.ThrowIfNull(random);
            return random.Next(2) == 0 ? CodeLanguageEnum.Python : CodeLanguageEnum.JavaScript;
        }

        /// <summary>
        /// An identifier in the language's convention: snake_case stays as is in Python and becomes camelCase in
        /// JavaScript.
        /// </summary>
        /// <param name="language">Language.</param>
        /// <param name="snake">snake_case name.</param>
        /// <returns>Identifier.</returns>
        public static string Identifier(CodeLanguageEnum language, string snake)
        {
            ArgumentNullException.ThrowIfNull(snake);
            Guard.Defined(language, nameof(language));
            if (language == CodeLanguageEnum.Python) return snake;
            string[] parts = snake.Split('_', StringSplitOptions.RemoveEmptyEntries);
            StringBuilder sb = new StringBuilder(parts[0]);
            for (int i = 1; i < parts.Length; i++) sb.Append(Char.ToUpperInvariant(parts[i][0])).Append(parts[i].Substring(1));
            return sb.ToString();
        }

        /// <summary>
        /// Indentation for a nesting depth: four spaces per level in Python, two in JavaScript.
        /// </summary>
        /// <param name="language">Language.</param>
        /// <param name="depth">Depth. Clamped to 0 to 1000.</param>
        /// <returns>Spaces.</returns>
        public static string Indent(CodeLanguageEnum language, int depth)
        {
            Guard.Defined(language, nameof(language));
            depth = Math.Clamp(depth, 0, 1000);
            return new string(' ', depth * (language == CodeLanguageEnum.Python ? 4 : 2));
        }

        /// <summary>
        /// A list literal, the same in both languages: [1, 2, 3].
        /// </summary>
        /// <param name="values">Values.</param>
        /// <returns>Literal.</returns>
        public static string List(IEnumerable<long> values)
        {
            ArgumentNullException.ThrowIfNull(values);
            return "[" + String.Join(", ", values.Select(v => v.ToString(CultureInfo.InvariantCulture))) + "]";
        }

        /// <summary>
        /// Invariant integer text.
        /// </summary>
        /// <param name="value">Value. Any value is valid.</param>
        /// <returns>Text.</returns>
        public static string I(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Floor division as Python's // and JavaScript's Math.floor(a / b) compute it.
        /// </summary>
        /// <param name="a">Dividend. Not the lowest value when the divisor is -1.</param>
        /// <param name="b">Divisor, not zero.</param>
        /// <returns>Quotient rounded toward negative infinity.</returns>
        public static long FloorDiv(long a, long b)
        {
            ArgumentOutOfRangeException.ThrowIfZero(b);
            if (b == -1) return a == Int64.MinValue ? throw new ArgumentOutOfRangeException(nameof(a), a, "The quotient does not fit.") : -a;
            long q = a / b;
            if ((a % b != 0) && ((a < 0) != (b < 0))) q--;
            return q;
        }
    }
}
