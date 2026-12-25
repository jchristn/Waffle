namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;

    /// <summary>
    /// Every server setting.
    /// </summary>
    public class SettingsResponse
    {
        private List<SettingInfo> _Settings = new List<SettingInfo>();

        /// <summary>
        /// Settings, a fixed list of fewer than 100.
        /// </summary>
        public List<SettingInfo> Settings
        {
            get { return _Settings; }
            set { _Settings = Require.NoNulls(value); }
        }

        /// <summary>
        /// Whether a saved change waits for a restart.
        /// </summary>
        public bool RestartRequired { get; set; } = false;
    }
}
