namespace Waffle.Server.Core.Enums
{
    /// <summary>
    /// Which version of the tests that ship with Waffle a run uses.
    /// </summary>
    public enum FactoryTestsEnum
    {
        /// <summary>
        /// As they ship.
        /// </summary>
        Original,

        /// <summary>
        /// With the changes of the tenant.
        /// </summary>
        Changed
    }
}
