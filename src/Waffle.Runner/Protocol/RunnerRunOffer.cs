namespace Waffle.Runner.Protocol
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json;
    using System.Text.Json.Serialization;

    /// <summary>
    /// Offers a run. The runner answers runAccepted or runRefused. Sent by the server.
    /// </summary>
    public class RunnerRunOffer : RunnerMessage
    {
        private string _RunId = "";
        private long _LeaseEpoch = 1;
        private string? _Group = null;
        private RunnerSubject _Subject = new RunnerSubject();
        private RunnerRunSettings _Settings = new RunnerRunSettings();
        private List<RunnerPackRef> _Packs = new List<RunnerPackRef>();
        private RunnerTelemetryLevelEnum _TelemetryLevel = RunnerTelemetryLevelEnum.Full;

        /// <inheritdoc />
        public override string Type
        {
            get { return RunnerMessageTypes.RunOffer; }
        }

        /// <summary>
        /// The run.
        /// Limits: 1 to 64 letters, digits, _, -.
        /// </summary>
        [JsonRequired]
        public string RunId
        {
            get { return _RunId; }
            set { _RunId = RunnerGuard.Id(value); }
        }

        /// <summary>
        /// Lease the message belongs to.
        /// Limits: 1 to 9223372036854775807.
        /// Default 1.
        /// </summary>
        [JsonRequired]
        public long LeaseEpoch
        {
            get { return _LeaseEpoch; }
            set { _LeaseEpoch = RunnerGuard.Range(value, 1, Int64.MaxValue); }
        }

        /// <summary>
        /// Whose run it is: runs with the same group belong to the same tenant, and a measurement may name them to each other.
        /// Null when the server does not say, and then no run is named.
        /// Limits: 1 to 64 letters, digits, _, -.
        /// </summary>
        public string? Group
        {
            get { return _Group; }
            set { _Group = value == null ? null : RunnerGuard.Id(value); }
        }

        /// <summary>
        /// The model under test.
        /// </summary>
        [JsonRequired]
        public RunnerSubject Subject
        {
            get { return _Subject; }
            set { _Subject = RunnerGuard.NotNull(value); }
        }

        /// <summary>
        /// Judge, or null.
        /// </summary>
        public RunnerJudge? Judge { get; set; }

        /// <summary>
        /// What to run.
        /// </summary>
        [JsonRequired]
        public RunnerRunSettings Settings
        {
            get { return _Settings; }
            set { _Settings = RunnerGuard.NotNull(value); }
        }

        /// <summary>
        /// Run profile document.
        /// Limits: needs capability profiles.
        /// </summary>
        public JsonElement? Profile { get; set; }

        /// <summary>
        /// Task packs to run; needs capability packs.
        /// Limits: at most 64 items.
        /// </summary>
        public List<RunnerPackRef> Packs
        {
            get { return _Packs; }
            set { _Packs = RunnerGuard.Items(value, 64); }
        }

        /// <summary>
        /// Telemetry wanted. The runner lowers it to its own limit.
        /// Values: summary, standard, full; default full.
        /// </summary>
        public RunnerTelemetryLevelEnum TelemetryLevel
        {
            get { return _TelemetryLevel; }
            set { _TelemetryLevel = RunnerGuard.Defined(value); }
        }

        /// <summary>
        /// Whether prompts, replies and other content may be recorded.
        /// Default true.
        /// </summary>
        public bool CaptureContent { get; set; } = true;

        /// <inheritdoc />
        public override void Validate()
        {
            base.Validate();
            RunnerGuard.Required(RunId, "runId");
            Subject.Validate();
            Judge?.Validate();
            Settings.Validate();
            foreach (RunnerPackRef item in Packs) item.Validate();
        }
    }
}
