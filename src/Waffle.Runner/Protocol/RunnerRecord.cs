namespace Waffle.Runner.Protocol
{
    using System;
    using System.Text.Json;
    using System.Text.Json.Serialization;

    /// <summary>
    /// One telemetry record. The runner does not interpret its data.
    /// </summary>
    public class RunnerRecord : IRunnerValidated
    {
        private int _Attempt = 1;
        private long _Sequence = 1;
        private string _Kind = "";

        /// <summary>
        /// Runner process attempt that made the record.
        /// Limits: 1 to 1000000.
        /// Default 1.
        /// </summary>
        public int Attempt
        {
            get { return _Attempt; }
            set { _Attempt = RunnerGuard.Range(value, 1, 1000000); }
        }

        /// <summary>
        /// Position in the attempt, starting at 1. With attempt it identifies the record within the run.
        /// Limits: 1 to 9223372036854775807.
        /// Default 1.
        /// </summary>
        [JsonRequired]
        public long Sequence
        {
            get { return _Sequence; }
            set { _Sequence = RunnerGuard.Range(value, 1, RunnerProtocol.MaxSequence); }
        }

        /// <summary>
        /// Record kind. report is the final report; others belong to the telemetry catalog.
        /// Limits: 1 to 64 letters, digits, _, -.
        /// </summary>
        [JsonRequired]
        public string Kind
        {
            get { return _Kind; }
            set { _Kind = RunnerGuard.Id(value); }
        }

        /// <summary>
        /// The record. Missing when chunk is given.
        /// </summary>
        public JsonElement? Data { get; set; }

        /// <summary>
        /// Part of a large record, instead of data.
        /// </summary>
        public RunnerRecordChunk? Chunk { get; set; }

        /// <summary>
        /// Whether content was left out because the spool was nearly full.
        /// Default false.
        /// </summary>
        public bool ContentDropped { get; set; } = false;

        /// <inheritdoc />
        public void Validate()
        {
            RunnerGuard.Required(Kind, "kind");
            Chunk?.Validate();
            if ((Data == null) == (Chunk == null)) throw new RunnerProtocolException(RunnerErrorCodes.InvalidMessage, "A record needs either data or chunk.");
        }
    }
}
