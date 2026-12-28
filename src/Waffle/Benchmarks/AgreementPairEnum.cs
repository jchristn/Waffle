namespace Waffle.Benchmarks
{
    /// <summary>
    /// What two scores say about the order of two models.
    /// </summary>
    public enum AgreementPairEnum
    {
        /// <summary>
        /// At least one of the two differences is not clear.
        /// </summary>
        Open,

        /// <summary>
        /// Both differences are clear and have the same sign.
        /// </summary>
        Agrees,

        /// <summary>
        /// Both differences are clear and have opposite signs.
        /// </summary>
        Contradicts
    }
}
