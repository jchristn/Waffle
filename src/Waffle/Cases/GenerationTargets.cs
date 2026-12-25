namespace Waffle.Cases
{
    using System;

    /// <summary>
    /// Case targets that can differ by dimension, sub-dimension and template.
    /// </summary>
    internal sealed class GenerationTargets
    {
        internal Func<string, int> MinPerDimension { get; }

        internal Func<string, int> MinPerSubDimension { get; }

        internal Func<string, int?> FixedVariants { get; }

        internal Func<string, int> MaxVariants { get; }

        internal Func<string, int> MaxContextTokens { get; }

        internal int MaxRepeatsInARow { get; }

        internal GenerationTargets(Func<string, int> minPerDimension, Func<string, int> minPerSubDimension, Func<string, int?> fixedVariants, Func<string, int> maxVariants, Func<string, int> maxContextTokens, int maxRepeatsInARow)
        {
            MinPerDimension = Guard.NotNull(minPerDimension, nameof(minPerDimension));
            MinPerSubDimension = Guard.NotNull(minPerSubDimension, nameof(minPerSubDimension));
            FixedVariants = Guard.NotNull(fixedVariants, nameof(fixedVariants));
            MaxVariants = Guard.NotNull(maxVariants, nameof(maxVariants));
            MaxContextTokens = Guard.NotNull(maxContextTokens, nameof(maxContextTokens));
            MaxRepeatsInARow = Guard.Setting(maxRepeatsInARow, 1, 1000, nameof(maxRepeatsInARow));
        }
    }
}
