namespace Waffle.Generators.Review
{
    using System.Collections.Generic;

    /// <summary>
    /// The tasks generated changes are made from. Thread safe (immutable).
    /// </summary>
    public static class ReviewScenarios
    {
        private static readonly List<ReviewScenario> _All = new List<ReviewScenario>
        {
            PageScenario.Create(),
            MoveScenario.Create(),
            RetryScenario.Create(),
            QueryScenario.Create(),
            RangeScenario.Create(),
            CacheScenario.Create(),
            ParseScenario.Create(),
            AccessScenario.Create(),
            LinesScenario.Create(),
            QuotaScenario.Create()
        };

        /// <summary>
        /// Every scenario, in a fixed order. Treat them as read only.
        /// </summary>
        public static IReadOnlyList<ReviewScenario> All
        {
            get { return _All; }
        }
    }
}
