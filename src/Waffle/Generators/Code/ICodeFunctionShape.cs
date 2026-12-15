namespace Waffle.Generators.Code
{
    using System.Collections.Generic;
    using Waffle.Hashing;

    /// <summary>
    /// A function shape for code.bug and code.edit: it writes a 10 to 20 line function in Python or JavaScript,
    /// correct or with one planted mutation, and computes what the function returns for an input with a C# model of
    /// the same function.
    /// </summary>
    public interface ICodeFunctionShape
    {
        /// <summary>
        /// Shape id.
        /// </summary>
        string Id { get; }

        /// <summary>
        /// Function names in snake_case (camelCase in JavaScript).
        /// </summary>
        IReadOnlyList<string> Names { get; }

        /// <summary>
        /// The mutations the shape supports.
        /// </summary>
        IReadOnlyList<CodeMutation> Mutations { get; }

        /// <summary>
        /// A seeded input.
        /// </summary>
        /// <param name="random">Seeded random.</param>
        /// <returns>Input.</returns>
        CodeInput RandomInput(SeededRandom random);

        /// <summary>
        /// Write the function.
        /// </summary>
        /// <param name="language">Language.</param>
        /// <param name="name">Function name in the language's convention.</param>
        /// <param name="mutation">Mutation key, or null for the correct function.</param>
        /// <returns>Function with the line number of every mutation site.</returns>
        CodeFunction Write(CodeLanguageEnum language, string name, string? mutation);

        /// <summary>
        /// What the function returns.
        /// </summary>
        /// <param name="input">Input.</param>
        /// <param name="mutation">Mutation key, or null for the correct function.</param>
        /// <returns>Value.</returns>
        CodeValue Run(CodeInput input, string? mutation);
    }
}
