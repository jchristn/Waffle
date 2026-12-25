namespace Waffle.Runner.Protocol
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;

    /// <summary>
    /// Answers handshake. The link is open only when accepted is true. Sent by the server.
    /// </summary>
    public class RunnerHandshakeAck : RunnerMessage
    {
        private string? _Code = null;
        private string? _Reason = null;
        private string _ProtocolVersion = "";
        private string? _ServerVersion = null;
        private DateTime _ServerTimeUtc = DateTime.UnixEpoch;
        private List<string> _Capabilities = new List<string>();
        private List<RunnerRunInstruction> _Runs = new List<RunnerRunInstruction>();

        /// <inheritdoc />
        public override string Type
        {
            get { return RunnerMessageTypes.HandshakeAck; }
        }

        /// <summary>
        /// Whether the link is open.
        /// Default false.
        /// </summary>
        public bool Accepted { get; set; } = false;

        /// <summary>
        /// Error code of a refusal.
        /// Limits: at most 64 characters.
        /// </summary>
        public string? Code
        {
            get { return _Code; }
            set { _Code = RunnerGuard.OptionalText(value, 64); }
        }

        /// <summary>
        /// Why the link was refused, for people.
        /// Limits: cut at 1024 characters.
        /// </summary>
        public string? Reason
        {
            get { return _Reason; }
            set { _Reason = RunnerGuard.Clip(value, 1024); }
        }

        /// <summary>
        /// Protocol version of the server, sent with every answer.
        /// Limits: 1 to 16 characters.
        /// </summary>
        [JsonRequired]
        public string ProtocolVersion
        {
            get { return _ProtocolVersion; }
            set { _ProtocolVersion = RunnerGuard.Text(value, 16); }
        }

        /// <summary>
        /// Waffle version of the server.
        /// Limits: at most 64 characters.
        /// </summary>
        public string? ServerVersion
        {
            get { return _ServerVersion; }
            set { _ServerVersion = RunnerGuard.OptionalText(value, 64); }
        }

        /// <summary>
        /// Server clock. Used only to report a clock difference.
        /// Limits: ISO 8601, UTC.
        /// </summary>
        [JsonRequired]
        public DateTime ServerTimeUtc
        {
            get { return _ServerTimeUtc; }
            set { _ServerTimeUtc = RunnerGuard.Utc(value); }
        }

        /// <summary>
        /// Optional features of the server.
        /// Limits: at most 64 items of 1 to 64 characters.
        /// </summary>
        public List<string> Capabilities
        {
            get { return _Capabilities; }
            set { _Capabilities = RunnerGuard.Names(value, 64, 64); }
        }

        /// <summary>
        /// One entry for every run in handshake.activeRuns.
        /// Limits: at most 1000 items.
        /// </summary>
        public List<RunnerRunInstruction> Runs
        {
            get { return _Runs; }
            set { _Runs = RunnerGuard.Items(value, 1000); }
        }

        /// <inheritdoc />
        public override void Validate()
        {
            base.Validate();
            RunnerGuard.Required(ProtocolVersion, "protocolVersion");
            RunnerGuard.Required(ServerTimeUtc, "serverTimeUtc");
            foreach (RunnerRunInstruction item in Runs) item.Validate();
            if (!Accepted) RunnerGuard.Required(Code, "code");
        }
    }
}
