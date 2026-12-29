namespace Waffle.Runner.Protocol
{
    using System.Collections.Generic;

    /// <summary>
    /// Error codes of the runner protocol. A newer server or runner can send other codes.
    /// </summary>
    public static class RunnerErrorCodes
    {
        /// <summary>
        /// The message is not valid JSON or breaks a rule.
        /// </summary>
        public const string InvalidMessage = "invalidMessage";

        /// <summary>
        /// The message type is not known. The receiver ignores the message.
        /// </summary>
        public const string UnknownType = "unknownType";

        /// <summary>
        /// The message is larger than 2 MiB.
        /// </summary>
        public const string MessageTooLarge = "messageTooLarge";

        /// <summary>
        /// The first message was not a handshake or an answer to one.
        /// </summary>
        public const string HandshakeRequired = "handshakeRequired";

        /// <summary>
        /// No handshake or answer came within 15 seconds.
        /// </summary>
        public const string HandshakeTimeout = "handshakeTimeout";

        /// <summary>
        /// The major protocol versions differ.
        /// </summary>
        public const string VersionMismatch = "versionMismatch";

        /// <summary>
        /// The credential is missing, unknown, expired or belongs to another runner.
        /// </summary>
        public const string CredentialInvalid = "credentialInvalid";

        /// <summary>
        /// The credential was revoked. The runner cancels its runs.
        /// </summary>
        public const string CredentialRevoked = "credentialRevoked";

        /// <summary>
        /// The enrollment token is unknown, used or expired.
        /// </summary>
        public const string TokenInvalid = "tokenInvalid";

        /// <summary>
        /// The runner has no free run.
        /// </summary>
        public const string AtCapacity = "atCapacity";

        /// <summary>
        /// The runner is shutting down.
        /// </summary>
        public const string Stopping = "stopping";

        /// <summary>
        /// The lease epoch is older than the current one.
        /// </summary>
        public const string StaleLease = "staleLease";

        /// <summary>
        /// The runner finished this lease before and delivered it.
        /// </summary>
        public const string AlreadyFinished = "alreadyFinished";

        /// <summary>
        /// The runner does not hold this run and lease.
        /// </summary>
        public const string UnknownRun = "unknownRun";

        /// <summary>
        /// This runner cannot do that kind of work.
        /// </summary>
        public const string Unsupported = "unsupported";

        /// <summary>
        /// The local policy does not allow the endpoint.
        /// </summary>
        public const string EndpointNotAllowed = "endpointNotAllowed";

        /// <summary>
        /// The local policy does not allow this key for this endpoint.
        /// </summary>
        public const string KeyNotAllowed = "keyNotAllowed";

        /// <summary>
        /// The key is allowed, but the runner has no value for it.
        /// </summary>
        public const string KeyMissing = "keyMissing";

        /// <summary>
        /// The local policy does not allow the harness.
        /// </summary>
        public const string HarnessNotAllowed = "harnessNotAllowed";

        /// <summary>
        /// No command with this name is defined on the runner.
        /// </summary>
        public const string CommandNotAllowed = "commandNotAllowed";

        /// <summary>
        /// The pack content is not approved on the runner.
        /// </summary>
        public const string PackNotAllowed = "packNotAllowed";

        /// <summary>
        /// The approved pack changed on disk since it was approved.
        /// </summary>
        public const string PackChanged = "packChanged";

        /// <summary>
        /// The local policy file cannot be read, so nothing is allowed.
        /// </summary>
        public const string PolicyUnreadable = "policyUnreadable";

        /// <summary>
        /// A suite file that the offer names is missing, incomplete or not the one that it describes. Send its parts and the offer again.
        /// </summary>
        public const string SuiteFilesIncomplete = "suiteFilesIncomplete";

        /// <summary>
        /// The suite files of the run are larger than the runner takes.
        /// </summary>
        public const string SuiteFilesTooLarge = "suiteFilesTooLarge";

        /// <summary>
        /// The subject or the run settings are invalid.
        /// </summary>
        public const string InvalidConfiguration = "invalidConfiguration";

        /// <summary>
        /// The model or endpoint returned an error.
        /// </summary>
        public const string SubjectFailed = "subjectFailed";

        /// <summary>
        /// The model answered a connection test with an empty reply.
        /// </summary>
        public const string EmptyReply = "emptyReply";

        /// <summary>
        /// The work took longer than its limit.
        /// </summary>
        public const string Timeout = "timeout";

        /// <summary>
        /// The run reached the longest run time that the owner allows.
        /// </summary>
        public const string TimeLimit = "timeLimit";

        /// <summary>
        /// The runner restarted too often while the run was active.
        /// </summary>
        public const string TooManyRestarts = "tooManyRestarts";

        /// <summary>
        /// The server rejected the lease.
        /// </summary>
        public const string LeaseLost = "leaseLost";

        /// <summary>
        /// Too many tests are running at once.
        /// </summary>
        public const string Busy = "busy";

        /// <summary>
        /// Too many attempts to enroll came from one address. Wait and try again.
        /// </summary>
        public const string TooManyAttempts = "tooManyAttempts";

        /// <summary>
        /// An unexpected error. The runner log has the details.
        /// </summary>
        public const string InternalError = "internalError";

        /// <summary>
        /// Every code of this version.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = new List<string>
        {
            InvalidMessage, UnknownType, MessageTooLarge, HandshakeRequired, HandshakeTimeout, VersionMismatch,
            CredentialInvalid, CredentialRevoked, TokenInvalid, AtCapacity, Stopping, StaleLease,
            AlreadyFinished, UnknownRun, Unsupported, EndpointNotAllowed, KeyNotAllowed, KeyMissing,
            HarnessNotAllowed, CommandNotAllowed, PackNotAllowed, PackChanged, PolicyUnreadable, SuiteFilesIncomplete, SuiteFilesTooLarge, InvalidConfiguration,
            SubjectFailed, EmptyReply, Timeout, TimeLimit, TooManyRestarts, LeaseLost, Busy,
            TooManyAttempts, InternalError
        };
    }
}
