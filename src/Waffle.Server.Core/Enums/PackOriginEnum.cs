namespace Waffle.Server.Core.Enums
{
    /// <summary>
    /// Whose packs a list has.
    /// </summary>
    public enum PackOriginEnum
    {
        /// <summary>
        /// Packs of the tenant.
        /// </summary>
        Own,

        /// <summary>
        /// Packs that ship with Waffle.
        /// </summary>
        BuiltIn,

        /// <summary>
        /// Both, the own ones first.
        /// </summary>
        All
    }
}
