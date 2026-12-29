namespace Waffle.Runner.Protocol
{
    /// <summary>
    /// Message types of protocol 1.0.
    /// </summary>
    public static class RunnerMessageTypes
    {
        /// <summary>
        /// Answers handshake.
        /// </summary>
        public const string HandshakeAck = "handshakeAck";

        /// <summary>
        /// Offers a run.
        /// </summary>
        public const string RunOffer = "runOffer";

        /// <summary>
        /// Carries a part of a suite file ahead of the offer that names it.
        /// </summary>
        public const string SuitePart = "suitePart";

        /// <summary>
        /// Finishes active trials and starts no new ones.
        /// </summary>
        public const string RunPause = "runPause";

        /// <summary>
        /// Continues a paused run.
        /// </summary>
        public const string RunResume = "runResume";

        /// <summary>
        /// Stops a run at any stage.
        /// </summary>
        public const string RunCancel = "runCancel";

        /// <summary>
        /// Sends one small request to a model.
        /// </summary>
        public const string SubjectTest = "subjectTest";

        /// <summary>
        /// Lists the models of an API endpoint.
        /// </summary>
        public const string ModelList = "modelList";

        /// <summary>
        /// Validates a task pack on the runner.
        /// </summary>
        public const string PackValidate = "packValidate";

        /// <summary>
        /// Acknowledges every sequenced message up to sequence, or rejects the lease.
        /// </summary>
        public const string TelemetryAck = "telemetryAck";

        /// <summary>
        /// Answers heartbeat.
        /// </summary>
        public const string HeartbeatAck = "heartbeatAck";

        /// <summary>
        /// The credential is no longer valid.
        /// </summary>
        public const string CredentialRevoked = "credentialRevoked";

        /// <summary>
        /// The first message on every link.
        /// </summary>
        public const string Handshake = "handshake";

        /// <summary>
        /// The run is stored on the runner and will be executed.
        /// </summary>
        public const string RunAccepted = "runAccepted";

        /// <summary>
        /// The run will not be executed.
        /// </summary>
        public const string RunRefused = "runRefused";

        /// <summary>
        /// Telemetry records.
        /// </summary>
        public const string TelemetryBatch = "telemetryBatch";

        /// <summary>
        /// A run changed state.
        /// </summary>
        public const string RunState = "runState";

        /// <summary>
        /// The last message of a run.
        /// </summary>
        public const string RunCompleted = "runCompleted";

        /// <summary>
        /// Answers subjectTest with the same correlationId.
        /// </summary>
        public const string SubjectTestResult = "subjectTestResult";

        /// <summary>
        /// Answers modelList with the same correlationId.
        /// </summary>
        public const string ModelListResult = "modelListResult";

        /// <summary>
        /// Answers packValidate with the same correlationId.
        /// </summary>
        public const string PackValidateResult = "packValidateResult";

        /// <summary>
        /// Shows that the runner is alive.
        /// </summary>
        public const string Heartbeat = "heartbeat";

        /// <summary>
        /// A message could not be handled.
        /// </summary>
        public const string Error = "error";
    }
}
