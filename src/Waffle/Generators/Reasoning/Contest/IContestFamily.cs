namespace Waffle.Generators.Reasoning.Contest
{
    using Waffle.Hashing;

    /// <summary>
    /// A family of competition-style problems whose answers a formula or a recurrence gives. The tests confirm every
    /// answer by counting.
    /// </summary>
    internal interface IContestFamily
    {
        /// <summary>
        /// Name of the family, a parameter of the case.
        /// </summary>
        string Name { get; }

        /// <summary>
        /// A problem of a level from 1 to 4.
        /// </summary>
        ContestProblem Build(SeededRandom random, int level);
    }
}
