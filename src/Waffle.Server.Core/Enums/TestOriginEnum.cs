namespace Waffle.Server.Core.Enums
{
    /// <summary>
    /// Where tests come from.
    /// </summary>
    public enum TestOriginEnum
    {
        /// <summary>
        /// Every suite the caller can see.
        /// </summary>
        All,

        /// <summary>
        /// The suites that ship with Waffle.
        /// </summary>
        BuiltIn,

        /// <summary>
        /// Stored suites of the tenant.
        /// </summary>
        Own
    }
}
