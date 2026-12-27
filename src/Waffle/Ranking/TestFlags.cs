namespace Waffle.Ranking
{
    using System.Collections.Generic;

    /// <summary>
    /// What the results of several models say against a test. A flag asks for a review. It never changes a score.
    /// </summary>
    public static class TestFlags
    {
        /// <summary>
        /// No model passed it in any trial. The key may be wrong, or the check may want something the prompt does not ask for.
        /// </summary>
        public const string NobodySolves = "nobodySolves";

        /// <summary>
        /// Every model passed it in every trial, so it says nothing about the difference between them.
        /// </summary>
        public const string EverybodySolves = "everybodySolves";

        /// <summary>
        /// Models that do well in the other tests do worse in it.
        /// </summary>
        public const string NegativeDiscrimination = "negativeDiscrimination";

        /// <summary>
        /// Every flag.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = new List<string> { NobodySolves, EverybodySolves, NegativeDiscrimination };
    }
}
