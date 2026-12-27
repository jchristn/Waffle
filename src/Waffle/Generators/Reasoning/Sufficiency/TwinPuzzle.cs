namespace Waffle.Generators.Reasoning.Sufficiency
{
    using System.Collections.Generic;

    /// <summary>
    /// Two puzzles that differ in one sentence: the facts of Closed settle the question, those of Open do not.
    /// </summary>
    internal sealed class TwinPuzzle
    {
        internal string Intro { get; }

        internal string Question { get; }

        internal List<string> Closed { get; }

        internal List<string> Open { get; }

        internal string Answer { get; }

        /// <summary>
        /// The possible answers separated by commas, or null for a number.
        /// </summary>
        internal string? Options { get; }

        internal TwinPuzzle(string intro, string question, List<string> closed, List<string> open, string answer, string? options)
        {
            Intro = intro;
            Question = question;
            Closed = closed;
            Open = open;
            Answer = answer;
            Options = options;
        }
    }
}
