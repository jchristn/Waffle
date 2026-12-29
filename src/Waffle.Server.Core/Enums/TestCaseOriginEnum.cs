namespace Waffle.Server.Core.Enums
{
    /// <summary>
    /// Where a case of a test comes from.
    /// </summary>
    public enum TestCaseOriginEnum
    {
        /// <summary>
        /// The test makes it.
        /// </summary>
        Generated,

        /// <summary>
        /// Somebody wrote it.
        /// </summary>
        Own,

        /// <summary>
        /// Somebody changed a generated one.
        /// </summary>
        Changed
    }
}
