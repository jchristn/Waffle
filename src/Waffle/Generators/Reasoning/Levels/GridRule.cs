namespace Waffle.Generators.Reasoning.Levels
{
    using System;

    /// <summary>
    /// A clue of a grid puzzle: one statement, exactly one of two, or a condition.
    /// </summary>
    internal sealed class GridRule
    {
        internal GridRule(GridAtom first, GridAtom? second = null, bool either = false)
        {
            First = first ?? throw new ArgumentNullException(nameof(first));
            Second = second;
            Either = either;
        }

        internal GridAtom First { get; }

        internal GridAtom? Second { get; }

        // With a second statement: exactly one of the two is true. Otherwise: if the first is true, the second is.
        internal bool Either { get; }
    }
}
