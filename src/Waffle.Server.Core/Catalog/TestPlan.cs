namespace Waffle.Server.Core.Catalog
{
    /// <summary>
    /// What a run with default settings takes from a test.
    /// </summary>
    internal sealed class TestPlan
    {
        /// <summary>
        /// Cases. 0 for a test that is off.
        /// </summary>
        internal int Cases { get; }

        /// <summary>
        /// Variants that the test is asked for, the largest number and one.
        /// </summary>
        internal int Variants { get; }

        /// <summary>
        /// Create.
        /// </summary>
        /// <param name="cases">Cases, 0 or more.</param>
        /// <param name="variants">Variants, 0 or more.</param>
        internal TestPlan(int cases, int variants)
        {
            Cases = Require.AtLeastZero(cases);
            Variants = Require.AtLeastZero(variants);
        }
    }
}
