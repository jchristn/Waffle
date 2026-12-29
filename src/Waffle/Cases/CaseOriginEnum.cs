namespace Waffle.Cases
{
    /// <summary>
    /// Where a case comes from.
    /// </summary>
    public enum CaseOriginEnum
    {
        /// <summary>
        /// A generator or the parameters of a literal template made it. Its content can differ with the seed of a run.
        /// </summary>
        Generated,

        /// <summary>
        /// It is written out in the suite, beside the generated ones. It never depends on the seed.
        /// </summary>
        Own,

        /// <summary>
        /// It is written out in the suite and takes the place of a generated case. It never depends on the seed.
        /// </summary>
        Changed
    }
}
