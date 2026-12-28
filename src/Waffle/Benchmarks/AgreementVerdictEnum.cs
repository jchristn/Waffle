namespace Waffle.Benchmarks
{
    /// <summary>
    /// What a comparison of a dimension with a public benchmark says. docs/BENCHMARK_PLAN.md has the conditions.
    /// </summary>
    public enum AgreementVerdictEnum
    {
        /// <summary>
        /// Too few models, or the interval leaves both open.
        /// </summary>
        Undecided,

        /// <summary>
        /// Models that do better in the one do better in the other.
        /// </summary>
        Agrees,

        /// <summary>
        /// The two order the models differently.
        /// </summary>
        Disagrees
    }
}
