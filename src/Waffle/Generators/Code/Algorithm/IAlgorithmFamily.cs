namespace Waffle.Generators.Code.Algorithm
{
    using Waffle.Hashing;

    /// <summary>
    /// A family of problems for code.algorithm.
    /// </summary>
    public interface IAlgorithmFamily
    {
        /// <summary>
        /// Family id.
        /// </summary>
        string Id { get; }

        /// <summary>
        /// Draw a problem.
        /// </summary>
        /// <param name="random">Seeded random. Not null.</param>
        /// <param name="level">Level, 1 to 5. Clamped. Higher levels have more to go through.</param>
        /// <returns>Problem; a shortcut may give the right answer.</returns>
        AlgorithmProblem Build(SeededRandom random, int level);
    }
}
