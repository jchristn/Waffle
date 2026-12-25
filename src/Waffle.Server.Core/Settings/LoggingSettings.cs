namespace Waffle.Server.Core.Settings
{
    using System;

    /// <summary>
    /// Settings: logging.
    /// </summary>
    public class LoggingSettings
    {
        private string _Level = "info";
        private string? _Filename = null;
        private string? _SyslogHost = null;
        private int _SyslogPort = 514;
        private int _RetentionDays = 30;

        /// <summary>
        /// Lowest severity to log: <c>debug</c>, <c>info</c>, <c>warn</c> or <c>error</c>. Default info.
        /// </summary>
        public string Level
        {
            get { return _Level; }
            set { _Level = SettingRules.OneOf(value, "logging.level", "debug", "info", "warn", "error"); }
        }

        /// <summary>
        /// Whether to log to the console. Default true.
        /// </summary>
        public bool Console { get; set; } = true;

        /// <summary>
        /// Log file. Empty writes no file. A date is added to the name. Default empty.
        /// </summary>
        public string? Filename
        {
            get { return _Filename; }
            set { _Filename = String.IsNullOrEmpty(value) ? null : Require.MaxLength(value, 1024, "logging.filename"); }
        }

        /// <summary>
        /// Syslog server. Empty sends nothing. Default empty.
        /// </summary>
        public string? SyslogHost
        {
            get { return _SyslogHost; }
            set { _SyslogHost = String.IsNullOrEmpty(value) ? null : Require.MaxLength(value, 1024, "logging.syslogHost"); }
        }

        /// <summary>
        /// Syslog port. Minimum 1, maximum 65535. Default 514.
        /// </summary>
        public int SyslogPort
        {
            get { return _SyslogPort; }
            set { _SyslogPort = Require.Range(value, 1, 65535, "logging.syslogPort"); }
        }

        /// <summary>
        /// Days to keep log files. Minimum 1, maximum 3650. Default 30.
        /// </summary>
        public int RetentionDays
        {
            get { return _RetentionDays; }
            set { _RetentionDays = Require.Range(value, 1, 3650, "logging.retentionDays"); }
        }
    }
}
