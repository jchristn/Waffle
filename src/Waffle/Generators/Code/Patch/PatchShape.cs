namespace Waffle.Generators.Code.Patch
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Generators.Code.Sketch;
    using Waffle.Hashing;

    /// <summary>
    /// A function for code.patch: its correct source, the sentence that says what it must return, and single-line edits
    /// that serve as planted bugs and as patches that are not right. The function takes a list of whole numbers and one
    /// whole number. Thread safe when the input delegate is.
    /// </summary>
    public class PatchShape
    {
        /// <summary>
        /// Placeholder of the function name in the source.
        /// </summary>
        public const string NamePlaceholder = "NAME";

        /// <summary>
        /// Shape id.
        /// </summary>
        public string Id { get; }

        /// <summary>
        /// Function names in snake_case.
        /// </summary>
        public IReadOnlyList<string> Names { get; }

        /// <summary>
        /// What the function must return, as a phrase that completes "returns ...".
        /// </summary>
        public string Purpose { get; }

        /// <summary>
        /// Correct source with NAME as the function name.
        /// </summary>
        public string Source { get; }

        /// <summary>
        /// Single-line edits of the correct source, each a plausible slip.
        /// </summary>
        public IReadOnlyList<SketchEdit> Edits { get; }

        /// <summary>
        /// Name of the second parameter.
        /// </summary>
        public string Parameter { get; }

        private readonly Func<SeededRandom, CodeInput> _Input;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="id">Shape id. Not null.</param>
        /// <param name="names">Function names, separated by spaces. Not null.</param>
        /// <param name="purpose">What the function returns. Not null.</param>
        /// <param name="source">Correct source. Not null.</param>
        /// <param name="input">Draws an input. Not null.</param>
        /// <param name="edits">Edits. Not null.</param>
        public PatchShape(string id, string names, string purpose, string source, Func<SeededRandom, CodeInput> input, params SketchEdit[] edits)
        {
            ArgumentNullException.ThrowIfNull(id);
            ArgumentNullException.ThrowIfNull(names);
            ArgumentNullException.ThrowIfNull(purpose);
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(input);
            Guard.NoNulls(edits, nameof(edits));
            Id = id;
            Names = names.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            Purpose = purpose;
            Source = source;
            _Input = input;
            Edits = edits;
            Parameter = source.Split(')')[0].Split(',').Last().Trim();
        }

        /// <summary>
        /// The correct program.
        /// </summary>
        /// <param name="name">Function name in snake_case. Not null.</param>
        /// <returns>Program.</returns>
        public SketchProgram Program(string name)
        {
            ArgumentNullException.ThrowIfNull(name);
            return SketchProgram.FromText(Source.Replace(NamePlaceholder, name, StringComparison.Ordinal));
        }

        /// <summary>
        /// A seeded input.
        /// </summary>
        /// <param name="random">Seeded random. Not null.</param>
        /// <returns>Input with an argument.</returns>
        public CodeInput RandomInput(SeededRandom random)
        {
            ArgumentNullException.ThrowIfNull(random);
            return _Input(random);
        }
    }
}
