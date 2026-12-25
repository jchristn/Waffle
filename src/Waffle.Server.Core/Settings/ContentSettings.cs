namespace Waffle.Server.Core.Settings
{
    /// <summary>
    /// Settings: captured content.
    /// </summary>
    public class ContentSettings
    {
        private string _Directory = "data/content";
        private long _LimitBytes = 21474836480;
        private int _WarnPercent = 80;

        /// <summary>
        /// Folder for captured content, reports and exports. Default data/content.
        /// </summary>
        public string Directory
        {
            get { return _Directory; }
            set { _Directory = SettingRules.Text(value, "content.directory"); }
        }

        /// <summary>
        /// Storage limit in bytes. At the limit, new runs capture at <c>standard</c>. Minimum 1048576, maximum 1125899906842624. Default 21474836480.
        /// </summary>
        public long LimitBytes
        {
            get { return _LimitBytes; }
            set { _LimitBytes = Require.Range(value, 1048576L, 1125899906842624L, "content.limitBytes"); }
        }

        /// <summary>
        /// Share of the limit at which the server warns, in percent. Minimum 1, maximum 100. Default 80.
        /// </summary>
        public int WarnPercent
        {
            get { return _WarnPercent; }
            set { _WarnPercent = Require.Range(value, 1, 100, "content.warnPercent"); }
        }
    }
}
