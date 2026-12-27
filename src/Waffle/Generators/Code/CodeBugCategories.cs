namespace Waffle.Generators.Code
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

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

        /// <summary>
        /// What each category means, one per line, for the prompt.
        /// </summary>
        /// <returns>The lines.</returns>
        public static string Explained()
        {
            return "- " + OffByOne + ": a loop or an index starts or ends one position too early or too late\n"
                + "- " + WrongOperator + ": a comparison or calculation uses the wrong operator\n"
                + "- " + WrongVariable + ": the wrong variable or element is used\n"
                + "- " + MissingReturn + ": the result is worked out but not returned\n"
                + "- " + WrongInitialValue + ": a variable that collects the result starts with the wrong value\n"
                + "- " + IntegerDivision + ": the result of a division is not rounded to a whole number as it should be, or is rounded when it should not be";
        }

        /// <summary>
        /// The answers that name the category of a mutation. Some lines fit two categories: a loop that ends at &lt; instead of &lt;= is off by
        /// one and has the wrong operator.
        /// </summary>
        /// <param name="shape">Shape of the function.</param>
        /// <param name="mutation">The mutation.</param>
        /// <param name="language">Language of the function.</param>
        /// <returns>The accepted answers, the category of the mutation first.</returns>
        /// <exception cref="ArgumentNullException">Thrown when the shape or the mutation is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Thrown when the language is not defined.</exception>
        public static string[] AcceptedFor(ICodeFunctionShape shape, CodeMutation mutation, CodeLanguageEnum language)
        {
            ArgumentNullException.ThrowIfNull(shape);
            ArgumentNullException.ThrowIfNull(mutation);
            Guard.Defined(language, nameof(language));
            string? second = null;
            if (mutation.Category == IntegerDivision) second = WrongOperator;
            else if (mutation.Category == WrongOperator && shape.Id == "meanAbove") second = OffByOne;
            else if (mutation.Category == OffByOne)
            {
                if (shape.Id == "bestWindow" && language != CodeLanguageEnum.Python) second = WrongOperator;
                else if (shape.Id == "cappedSum" || shape.Id == "countPairs") second = WrongInitialValue;
            }
            return second == null ? Accepted(mutation.Category) : Accepted(mutation.Category).Concat(Accepted(second)).ToArray();
        }
    }
}
