namespace Waffle.Generators.Review
{
    using System.Collections.Generic;

    /// <summary>
    /// Scenarios in which the change is right or wrong depending on another file: a unit, an order of arguments, what a result means.
    /// Each is written in Python and in TypeScript.
    /// </summary>
    public static class ReviewLinkedScenarios
    {
        private static readonly List<ReviewScenario> _All = new List<ReviewScenario> { OverdueScenario.Create(), ReserveScenario.Create(), InvoiceScenario.Create(), FetchScenario.Create() };

        /// <summary>
        /// All of them.
        /// </summary>
        public static IReadOnlyList<ReviewScenario> All
        {
            get { return _All; }
        }
    }
}
