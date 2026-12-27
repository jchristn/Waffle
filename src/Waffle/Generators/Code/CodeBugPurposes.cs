namespace Waffle.Generators.Code
{
    using System;

    /// <summary>
    /// What each function of the bug templates is for. Without it a test that expects another value could be right.
    /// </summary>
    public static class CodeBugPurposes
    {
        /// <summary>
        /// The purpose of a function, as a sentence for the prompt.
        /// </summary>
        /// <param name="shape">Shape of the function.</param>
        /// <returns>The sentence, or an empty string for a shape that has none.</returns>
        /// <exception cref="ArgumentNullException">Thrown when the shape is null.</exception>
        public static string For(ICodeFunctionShape shape)
        {
            ArgumentNullException.ThrowIfNull(shape);
            return shape.Id switch
            {
                "meanAbove" => "It should return the mean of the values above `limit`, rounded down to a whole number, or 0 when there are none. A value equal to `limit` is not above it.",
                "countPairs" => "It should return how many pairs of values at two different positions add up to `target`, counting each pair once.",
                "maxGain" => "It should return the largest rise from one price to a later one, or 0 when no price is followed by a higher one.",
                "bestWindow" => "It should return the largest sum of `size` values in a row, divided by `size` and rounded down to a whole number, or 0 when `size` is below 1 or there are fewer than `size` values.",
                "cappedSum" => "It should return the sum of the values, where a value above `cap` counts as `cap`.",
                _ => ""
            };
        }
    }
}
