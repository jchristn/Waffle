namespace Waffle.Benchmarks
{
    /// <summary>
    /// Models of a comparison.
    /// </summary>
    public enum AgreementPartEnum
    {
        /// <summary>
        /// Models whose replies were not used to change tests. Only these support a claim.
        /// </summary>
        Confirmation,

        /// <summary>
        /// Models whose replies may be used to find faults in tests.
        /// </summary>
        Development,

        /// <summary>
        /// Both together.
        /// </summary>
        All
    }
}
