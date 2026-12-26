namespace Waffle.Server.Core.Enums
{
    /// <summary>
    /// Which master key encrypted a stored secret.
    /// </summary>
    public enum SecretKeyStateEnum
    {
        /// <summary>
        /// The key the server uses now.
        /// </summary>
        Current,

        /// <summary>
        /// The former key in <c>security.previousMasterKey</c>. Store the secret again before that key goes away.
        /// </summary>
        Previous,

        /// <summary>
        /// The built-in development key, which everybody knows, although the server has its own key now.
        /// </summary>
        Development,

        /// <summary>
        /// A key this server does not have. The secret cannot be read until that key comes back or the secret is stored again.
        /// </summary>
        Missing
    }
}
