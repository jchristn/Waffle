namespace Waffle.Generators.Reasoning.Mistake
{
    using System.Collections.Generic;

    /// <summary>
    /// A problem and a chain of steps about it, with the number of the first wrong step.
    /// </summary>
    internal sealed class MistakeChain
    {
        /// <summary>
        /// The facts, the rules and what a step says.
        /// </summary>
        internal string Problem { get; }

        internal List<string> Steps { get; }

        /// <summary>
        /// Number of the first wrong step, or 0 when every step is right.
        /// </summary>
        internal int Wrong { get; }

        internal MistakeChain(string problem, List<string> steps, int wrong)
        {
            Problem = Guard.NotBlank(problem);
            Steps = Guard.NoNulls(steps);
            Wrong = Guard.Range(wrong, 0, steps.Count, nameof(wrong))!.Value;
        }
    }
}
