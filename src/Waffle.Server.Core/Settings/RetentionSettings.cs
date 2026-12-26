namespace Waffle.Server.Core.Settings
{
    /// <summary>
    /// Settings: how long records are kept.
    /// </summary>
    public class RetentionSettings
    {
        private int _ContentDays = 30;
        private int _TelemetryDays = 365;
        private int _RequestHistoryDays = 30;
        private int _AuditDays = 365;
        private int _JobDays = 30;
        private int _PausedRunDays = 0;
        private int _SweepMinutes = 60;

        /// <summary>
        /// Days to keep captured content of runs that are not pinned, with the journal that a run which did not complete is
        /// continued from. Minimum 1, maximum 3650. Default 30.
        /// </summary>
        public int ContentDays
        {
            get { return _ContentDays; }
            set { _ContentDays = Require.Range(value, 1, 3650, "retention.contentDays"); }
        }

        /// <summary>
        /// Days to keep detailed telemetry rows. Scores, checks and performance results are kept. Minimum 1, maximum 3650. Default 90.
        /// </summary>
        public int TelemetryDays
        {
            get { return _TelemetryDays; }
            set { _TelemetryDays = Require.Range(value, 1, 3650, "retention.telemetryDays"); }
        }

        /// <summary>
        /// Days to keep request history. Minimum 1, maximum 3650. Default 30.
        /// </summary>
        public int RequestHistoryDays
        {
            get { return _RequestHistoryDays; }
            set { _RequestHistoryDays = Require.Range(value, 1, 3650, "retention.requestHistoryDays"); }
        }

        /// <summary>
        /// Days to keep audit events. Minimum 1, maximum 3650. Default 365.
        /// </summary>
        public int AuditDays
        {
            get { return _AuditDays; }
            set { _AuditDays = Require.Range(value, 1, 3650, "retention.auditDays"); }
        }

        /// <summary>
        /// Days to keep finished jobs and exported files. Minimum 1, maximum 3650. Default 30.
        /// </summary>
        public int JobDays
        {
            get { return _JobDays; }
            set { _JobDays = Require.Range(value, 1, 3650, "retention.jobDays"); }
        }

        /// <summary>
        /// Days after which a run that is still paused, unchanged and not pinned, is cancelled. Its journal and content then
        /// go like those of other runs that ended. Minimum 0, which never cancels one, maximum 3650. Default 0.
        /// </summary>
        public int PausedRunDays
        {
            get { return _PausedRunDays; }
            set { _PausedRunDays = Require.Range(value, 0, 3650, "retention.pausedRunDays"); }
        }

        /// <summary>
        /// Minutes between clean-ups. Minimum 1, maximum 1440. Default 60.
        /// </summary>
        public int SweepMinutes
        {
            get { return _SweepMinutes; }
            set { _SweepMinutes = Require.Range(value, 1, 1440, "retention.sweepMinutes"); }
        }
    }
}
