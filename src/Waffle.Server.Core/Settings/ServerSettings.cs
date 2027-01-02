namespace Waffle.Server.Core.Settings
{
    /// <summary>
    /// Every setting of the server.
    /// </summary>
    public class ServerSettings
    {
        private RestSettings _Rest = new RestSettings();
        private DatabaseSettings _Database = new DatabaseSettings();
        private SecuritySettings _Security = new SecuritySettings();
        private RunsSettings _Runs = new RunsSettings();
        private ContentSettings _Content = new ContentSettings();
        private RetentionSettings _Retention = new RetentionSettings();
        private RequestHistorySettings _RequestHistory = new RequestHistorySettings();
        private LoggingSettings _Logging = new LoggingSettings();
        private MetricsSettings _Metrics = new MetricsSettings();
        private PublishingSettings _Publishing = new PublishingSettings();

        /// <summary>
        /// HTTP listener.
        /// </summary>
        public RestSettings Rest
        {
            get { return _Rest; }
            set { _Rest = Require.NotNull(value); }
        }

        /// <summary>
        /// Database.
        /// </summary>
        public DatabaseSettings Database
        {
            get { return _Database; }
            set { _Database = Require.NotNull(value); }
        }

        /// <summary>
        /// Keys, sessions and sign-in.
        /// </summary>
        public SecuritySettings Security
        {
            get { return _Security; }
            set { _Security = Require.NotNull(value); }
        }

        /// <summary>
        /// Run execution.
        /// </summary>
        public RunsSettings Runs
        {
            get { return _Runs; }
            set { _Runs = Require.NotNull(value); }
        }

        /// <summary>
        /// Captured content.
        /// </summary>
        public ContentSettings Content
        {
            get { return _Content; }
            set { _Content = Require.NotNull(value); }
        }

        /// <summary>
        /// How long records are kept.
        /// </summary>
        public RetentionSettings Retention
        {
            get { return _Retention; }
            set { _Retention = Require.NotNull(value); }
        }

        /// <summary>
        /// Request history.
        /// </summary>
        public RequestHistorySettings RequestHistory
        {
            get { return _RequestHistory; }
            set { _RequestHistory = Require.NotNull(value); }
        }

        /// <summary>
        /// Logging.
        /// </summary>
        public LoggingSettings Logging
        {
            get { return _Logging; }
            set { _Logging = Require.NotNull(value); }
        }

        /// <summary>
        /// Metrics and traces of the server.
        /// </summary>
        public MetricsSettings Metrics
        {
            get { return _Metrics; }
            set { _Metrics = Require.NotNull(value); }
        }

        /// <summary>
        /// Publishing benchmark results to waffletest.com.
        /// </summary>
        public PublishingSettings Publishing
        {
            get { return _Publishing; }
            set { _Publishing = Require.NotNull(value); }
        }
    }
}
