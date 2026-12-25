namespace Waffle.Server.Core.Requests
{
    using System.Collections.Generic;

    /// <summary>
    /// Settings to change.
    /// </summary>
    public class SettingsUpdateRequest
    {
        /// <summary>
        /// Setting name to new value as text. Null restores the default. Send a secret only to replace it.
        /// </summary>
        public Dictionary<string, string?>? Values { get; set; }
    }
}
