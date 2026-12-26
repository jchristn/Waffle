namespace Waffle.Generators.Code
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// The fixed vocabulary of bug categories for code.bug.
    /// </summary>
    public static class CodeBugCategories
    {
        /// <summary>
        /// A loop or range bound off by one.
        /// </summary>
        public const string OffByOne = "off-by-one";

        /// <summary>
        /// A wrong comparison or arithmetic operator.
        /// </summary>
        public const string WrongOperator = "wrong-operator";

        /// <summary>
        /// The wrong variable used.
        /// </summary>
        public const string WrongVariable = "wrong-variable";

        /// <summary>
        /// A value computed but not returned.
        /// </summary>
        public const string MissingReturn = "missing-return";

        /// <summary>
        /// A variable initialized to the wrong value.
        /// </summary>
        public const string WrongInitialValue = "wrong-initial-value";

        /// <summary>
        /// True division where integer division is needed.
        /// </summary>
        public const string IntegerDivision = "integer-division";

        /// <summary>
        /// Every category, in the order the prompt lists them.
        /// </summary>
        public static readonly IReadOnlyList<string> All = new List<string>
        {
            OffByOne, WrongOperator, WrongVariable, MissingReturn, WrongInitialValue, IntegerDivision
        };

        /// <summary>
        /// Accepted spellings of a category: the hyphenated form and the same words separated by spaces.
        /// </summary>
        /// <param name="category">Category.</param>
        /// <returns>Accepted answers.</returns>
        public static string[] Accepted(string category)
        {
            ArgumentNullException.ThrowIfNull(category);
            return new string[] { category, category.Replace('-', ' ') };
        }
    }
}
