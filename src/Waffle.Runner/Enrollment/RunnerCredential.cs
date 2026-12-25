namespace Waffle.Runner.Enrollment
{
    using System;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// What a runner needs to open its link. Stored in an owner-only file. The secret must never be logged.
    /// </summary>
    public class RunnerCredential
    {
        private string _Server = "";
        private string _RunnerId = "";
        private string _Name = "";
        private string _Secret = "";
        private DateTime _EnrolledUtc = DateTime.UnixEpoch;

        /// <summary>
        /// Server address.
        /// Not empty, at most 2048 characters.
        /// </summary>
        public string Server
        {
            get { return _Server; }
            set { _Server = RunnerGuard.Text(value, 2048); }
        }

        /// <summary>
        /// Whether the user accepted a server without TLS.
        /// Default false.
        /// </summary>
        public bool AllowInsecure { get; set; } = false;

        /// <summary>
        /// Id of this runner.
        /// 1 to 64 letters, digits, _ or -.
        /// </summary>
        public string RunnerId
        {
            get { return _RunnerId; }
            set { _RunnerId = RunnerGuard.Id(value); }
        }

        /// <summary>
        /// Name shown to people.
        /// 1 to 128 characters.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = RunnerGuard.Name(value, 128); }
        }

        /// <summary>
        /// The secret.
        /// 16 to 4096 printable characters.
        /// </summary>
        public string Secret
        {
            get { return _Secret; }
            set { _Secret = RunnerGuard.Credential(value); }
        }

        /// <summary>
        /// When the runner was enrolled, in UTC.
        /// </summary>
        public DateTime EnrolledUtc
        {
            get { return _EnrolledUtc; }
            set { _EnrolledUtc = RunnerGuard.Utc(value); }
        }
    }
}
