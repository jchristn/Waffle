namespace Waffle.Runner.Protocol
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;

    /// <summary>
    /// The first message on every link. Sent by the runner.
    /// </summary>
    public class RunnerHandshake : RunnerMessage
    {
        private string _RunnerId = "";
        private string _Name = "";
        private string _ProtocolVersion = "";
        private string _WaffleVersion = "";
        private string _Platform = "";
        private string _Architecture = "";
        private DateTime _SentUtc = DateTime.UnixEpoch;
        private int _MaxRuns = 1;
        private int _MaxConcurrency = 4;
        private RunnerTelemetryLevelEnum _MaxTelemetryLevel = RunnerTelemetryLevelEnum.Full;
        private List<string> _Capabilities = new List<string>();
        private List<string> _Labels = new List<string>();
        private List<string> _Harnesses = new List<string>();
        private List<string> _Commands = new List<string>();
        private List<RunnerPackRef> _Packs = new List<RunnerPackRef>();
        private List<RunnerActiveRun> _ActiveRuns = new List<RunnerActiveRun>();
        private List<RunnerKeptRun> _KeptRuns = new List<RunnerKeptRun>();
        private int _Reconnects = 0;
        private int _HeartbeatIntervalMs = 15000;

        /// <inheritdoc />
        public override string Type
        {
            get { return RunnerMessageTypes.Handshake; }
        }

        /// <summary>
        /// Runner id from enrollment.
        /// Limits: 1 to 64 letters, digits, _, -.
        /// </summary>
        [JsonRequired]
        public string RunnerId
        {
            get { return _RunnerId; }
            set { _RunnerId = RunnerGuard.Id(value); }
        }

        /// <summary>
        /// Name shown to people.
        /// Limits: 1 to 128 characters.
        /// </summary>
        [JsonRequired]
        public string Name
        {
            get { return _Name; }
            set { _Name = RunnerGuard.Text(value, 128); }
        }

        /// <summary>
        /// Protocol version, major.minor.
        /// Limits: 1 to 16 characters.
        /// </summary>
        [JsonRequired]
        public string ProtocolVersion
        {
            get { return _ProtocolVersion; }
            set { _ProtocolVersion = RunnerGuard.Text(value, 16); }
        }

        /// <summary>
        /// Waffle version of the runner.
        /// Limits: 1 to 64 characters.
        /// </summary>
        [JsonRequired]
        public string WaffleVersion
        {
            get { return _WaffleVersion; }
            set { _WaffleVersion = RunnerGuard.Text(value, 64); }
        }

        /// <summary>
        /// Operating system.
        /// Limits: 1 to 256 characters.
        /// </summary>
        [JsonRequired]
        public string Platform
        {
            get { return _Platform; }
            set { _Platform = RunnerGuard.Text(value, 256); }
        }

        /// <summary>
        /// Processor architecture.
        /// Limits: 1 to 32 characters.
        /// </summary>
        [JsonRequired]
        public string Architecture
        {
            get { return _Architecture; }
            set { _Architecture = RunnerGuard.Text(value, 32); }
        }

        /// <summary>
        /// Runner clock.
        /// Limits: ISO 8601, UTC.
        /// </summary>
        [JsonRequired]
        public DateTime SentUtc
        {
            get { return _SentUtc; }
            set { _SentUtc = RunnerGuard.Utc(value); }
        }

        /// <summary>
        /// Runs the runner takes at a time.
        /// Limits: 1 to 64.
        /// Default 1.
        /// </summary>
        public int MaxRuns
        {
            get { return _MaxRuns; }
            set { _MaxRuns = RunnerGuard.Range(value, 1, 64); }
        }

        /// <summary>
        /// Largest number of trials at a time in one run.
        /// Limits: 1 to 64.
        /// Default 4.
        /// </summary>
        public int MaxConcurrency
        {
            get { return _MaxConcurrency; }
            set { _MaxConcurrency = RunnerGuard.Range(value, 1, 64); }
        }

        /// <summary>
        /// Highest telemetry level the owner allows.
        /// Values: summary, standard, full; default full.
        /// </summary>
        public RunnerTelemetryLevelEnum MaxTelemetryLevel
        {
            get { return _MaxTelemetryLevel; }
            set { _MaxTelemetryLevel = RunnerGuard.Defined(value); }
        }

        /// <summary>
        /// Features, see Capabilities.
        /// Limits: at most 64 items of 1 to 64 characters.
        /// </summary>
        public List<string> Capabilities
        {
            get { return _Capabilities; }
            set { _Capabilities = RunnerGuard.Names(value, 64, 64); }
        }

        /// <summary>
        /// Labels that a run can ask for.
        /// Limits: at most 64 items of 1 to 64 characters.
        /// </summary>
        public List<string> Labels
        {
            get { return _Labels; }
            set { _Labels = RunnerGuard.Names(value, 64, 64); }
        }

        /// <summary>
        /// Harnesses that the owner allows.
        /// Limits: at most 64 items of 1 to 64 characters.
        /// </summary>
        public List<string> Harnesses
        {
            get { return _Harnesses; }
            set { _Harnesses = RunnerGuard.Names(value, 64, 64); }
        }

        /// <summary>
        /// Names of the commands that the owner defined.
        /// Limits: at most 256 items of 1 to 64 characters.
        /// </summary>
        public List<string> Commands
        {
            get { return _Commands; }
            set { _Commands = RunnerGuard.Names(value, 256, 64); }
        }

        /// <summary>
        /// Packs that the owner approved.
        /// Limits: at most 256 items.
        /// </summary>
        public List<RunnerPackRef> Packs
        {
            get { return _Packs; }
            set { _Packs = RunnerGuard.Items(value, 256); }
        }

        /// <summary>
        /// Every run whose messages are not all acknowledged.
        /// Limits: at most 1000 items.
        /// </summary>
        public List<RunnerActiveRun> ActiveRuns
        {
            get { return _ActiveRuns; }
            set { _ActiveRuns = RunnerGuard.Items(value, 1000); }
        }

        /// <summary>
        /// Runs that ended before they were complete and can continue here under a new lease, also those whose end is not acknowledged.
        /// Limits: at most 1000 items.
        /// </summary>
        public List<RunnerKeptRun> KeptRuns
        {
            get { return _KeptRuns; }
            set { _KeptRuns = RunnerGuard.Items(value, 1000); }
        }

        /// <summary>
        /// Links made since the runner started, less one.
        /// Limits: 0 or more; a negative value becomes 0.
        /// Default 0.
        /// </summary>
        public int Reconnects
        {
            get { return _Reconnects; }
            set { _Reconnects = RunnerGuard.Count(value); }
        }

        /// <summary>
        /// Time between heartbeats.
        /// Limits: 1 to 3600000.
        /// Default 15000.
        /// </summary>
        public int HeartbeatIntervalMs
        {
            get { return _HeartbeatIntervalMs; }
            set { _HeartbeatIntervalMs = RunnerGuard.Range(value, 1, 3600000); }
        }

        /// <inheritdoc />
        public override void Validate()
        {
            base.Validate();
            RunnerGuard.Required(RunnerId, "runnerId");
            RunnerGuard.Required(Name, "name");
            RunnerGuard.Required(ProtocolVersion, "protocolVersion");
            RunnerGuard.Required(WaffleVersion, "waffleVersion");
            RunnerGuard.Required(Platform, "platform");
            RunnerGuard.Required(Architecture, "architecture");
            RunnerGuard.Required(SentUtc, "sentUtc");
            foreach (RunnerPackRef item in Packs) item.Validate();
            foreach (RunnerActiveRun item in ActiveRuns) item.Validate();
            foreach (RunnerKeptRun item in KeptRuns) item.Validate();
        }
    }
}
