namespace Waffle.Runner
{
    using System;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// Waits and time limits of the runner. The defaults are part of docs/RUNNER_PROTOCOL.md. Tests use shorter ones.
    /// Every value must be between 1 millisecond and 1 day.
    /// </summary>
    public class RunnerTimings
    {
        private static readonly TimeSpan _Min = TimeSpan.FromMilliseconds(1);
        private static readonly TimeSpan _Max = TimeSpan.FromDays(1);
        private TimeSpan _HandshakeTimeout = TimeSpan.FromSeconds(15);
        private TimeSpan _ConnectTimeout = TimeSpan.FromSeconds(15);
        private TimeSpan _HeartbeatInterval = TimeSpan.FromSeconds(15);
        private TimeSpan _BusyHeartbeatInterval = TimeSpan.FromSeconds(2);
        private TimeSpan _DeadLinkTimeout = TimeSpan.FromSeconds(45);
        private TimeSpan _DropDelay = TimeSpan.FromSeconds(3);
        private TimeSpan _FirstRefusalDelay = TimeSpan.FromSeconds(10);
        private TimeSpan _LongestRefusalDelay = TimeSpan.FromMinutes(5);
        private TimeSpan _AcknowledgementTimeout = TimeSpan.FromSeconds(60);
        private TimeSpan _CloseTimeout = TimeSpan.FromSeconds(5);
        private TimeSpan _BatchInterval = TimeSpan.FromSeconds(1);
        private TimeSpan _TestTimeout = TimeSpan.FromSeconds(60);
        private TimeSpan _PackValidateTimeout = TimeSpan.FromMinutes(15);
        private TimeSpan _MinuteLength = TimeSpan.FromMinutes(1);
        private TimeSpan _SuitePartsTimeout = TimeSpan.FromMinutes(5);
        private TimeSpan _StopTimeout = TimeSpan.FromSeconds(30);

        /// <summary>
        /// Time the server has to answer the handshake.
        /// Default 15 seconds, minimum 1 millisecond, maximum 1 day.
        /// </summary>
        public TimeSpan HandshakeTimeout
        {
            get { return _HandshakeTimeout; }
            set { _HandshakeTimeout = RunnerGuard.Range(value, _Min, _Max); }
        }

        /// <summary>
        /// Time to open the WebSocket.
        /// Default 15 seconds, minimum 1 millisecond, maximum 1 day.
        /// </summary>
        public TimeSpan ConnectTimeout
        {
            get { return _ConnectTimeout; }
            set { _ConnectTimeout = RunnerGuard.Range(value, _Min, _Max); }
        }

        /// <summary>
        /// Time between heartbeats.
        /// Default 15 seconds, minimum 1 millisecond, maximum 1 day.
        /// </summary>
        public TimeSpan HeartbeatInterval
        {
            get { return _HeartbeatInterval; }
            set { _HeartbeatInterval = RunnerGuard.Range(value, _Min, _Max); }
        }

        /// <summary>
        /// Time between heartbeats while a run is active, because they carry its progress. Has no effect when it is longer than <see cref="HeartbeatInterval"/>.
        /// Default 2 seconds, minimum 1 millisecond, maximum 1 day.
        /// </summary>
        public TimeSpan BusyHeartbeatInterval
        {
            get { return _BusyHeartbeatInterval; }
            set { _BusyHeartbeatInterval = RunnerGuard.Range(value, _Min, _Max); }
        }

        /// <summary>
        /// A link with no heartbeat answer for this long, or for three heartbeat intervals if that is longer, is dropped.
        /// Default 45 seconds, minimum 1 millisecond, maximum 1 day.
        /// </summary>
        public TimeSpan DeadLinkTimeout
        {
            get { return _DeadLinkTimeout; }
            set { _DeadLinkTimeout = RunnerGuard.Range(value, _Min, _Max); }
        }

        /// <summary>
        /// Wait after a link dropped or could not be made.
        /// Default 3 seconds, minimum 1 millisecond, maximum 1 day.
        /// </summary>
        public TimeSpan DropDelay
        {
            get { return _DropDelay; }
            set { _DropDelay = RunnerGuard.Range(value, _Min, _Max); }
        }

        /// <summary>
        /// Wait after the first refusal. It doubles with each refusal in a row.
        /// Default 10 seconds, minimum 1 millisecond, maximum 1 day.
        /// </summary>
        public TimeSpan FirstRefusalDelay
        {
            get { return _FirstRefusalDelay; }
            set { _FirstRefusalDelay = RunnerGuard.Range(value, _Min, _Max); }
        }

        /// <summary>
        /// Longest wait after a refusal.
        /// Default 5 minutes, minimum 1 millisecond, maximum 1 day.
        /// </summary>
        public TimeSpan LongestRefusalDelay
        {
            get { return _LongestRefusalDelay; }
            set { _LongestRefusalDelay = RunnerGuard.Range(value, _Min, _Max); }
        }

        /// <summary>
        /// Unacknowledged messages are sent again after this long without progress.
        /// Default 60 seconds, minimum 1 millisecond, maximum 1 day.
        /// </summary>
        public TimeSpan AcknowledgementTimeout
        {
            get { return _AcknowledgementTimeout; }
            set { _AcknowledgementTimeout = RunnerGuard.Range(value, _Min, _Max); }
        }

        /// <summary>
        /// Time for the closing handshake.
        /// Default 5 seconds, minimum 1 millisecond, maximum 1 day.
        /// </summary>
        public TimeSpan CloseTimeout
        {
            get { return _CloseTimeout; }
            set { _CloseTimeout = RunnerGuard.Range(value, _Min, _Max); }
        }

        /// <summary>
        /// Records are collected for this long before a batch is written.
        /// Default 1 second, minimum 1 millisecond, maximum 1 day.
        /// </summary>
        public TimeSpan BatchInterval
        {
            get { return _BatchInterval; }
            set { _BatchInterval = RunnerGuard.Range(value, _Min, _Max); }
        }

        /// <summary>
        /// Limit of a subject test or model list.
        /// Default 60 seconds, minimum 1 millisecond, maximum 1 day.
        /// </summary>
        public TimeSpan TestTimeout
        {
            get { return _TestTimeout; }
            set { _TestTimeout = RunnerGuard.Range(value, _Min, _Max); }
        }

        /// <summary>
        /// Limit of a pack validation, which runs the commands of the pack.
        /// Default 15 minutes, minimum 1 millisecond, maximum 1 day.
        /// </summary>
        public TimeSpan PackValidateTimeout
        {
            get { return _PackValidateTimeout; }
            set { _PackValidateTimeout = RunnerGuard.Range(value, _Min, _Max); }
        }

        /// <summary>
        /// Length of a minute in the longest run time of the policy. Only tests change it.
        /// Default 1 minute, minimum 1 millisecond, maximum 1 day.
        /// </summary>
        public TimeSpan MinuteLength
        {
            get { return _MinuteLength; }
            set { _MinuteLength = RunnerGuard.Range(value, _Min, _Max); }
        }

        /// <summary>
        /// Parts of suite files are dropped when neither another part nor the offer comes for this long.
        /// Default 5 minutes, minimum 1 millisecond, maximum 1 day.
        /// </summary>
        public TimeSpan SuitePartsTimeout
        {
            get { return _SuitePartsTimeout; }
            set { _SuitePartsTimeout = RunnerGuard.Range(value, _Min, _Max); }
        }

        /// <summary>
        /// Time a run has to stop when it is cancelled, replaced or the runner stops.
        /// Default 30 seconds, minimum 1 millisecond, maximum 1 day.
        /// </summary>
        public TimeSpan StopTimeout
        {
            get { return _StopTimeout; }
            set { _StopTimeout = RunnerGuard.Range(value, _Min, _Max); }
        }
    }
}
