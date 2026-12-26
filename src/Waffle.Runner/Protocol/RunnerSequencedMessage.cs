namespace Waffle.Runner.Protocol
{
    using System;
    using System.Globalization;
    using System.Text.Json.Serialization;

    /// <summary>
    /// A message that stays on the runner until the server acknowledges it. It can arrive more than once; its delivery id
    /// is the same each time.
    /// </summary>
    public abstract class RunnerSequencedMessage : RunnerMessage
    {
        private string _RunId = "";
        private long _LeaseEpoch = 1;
        private long _Sequence = 1;
        private string? _DeliveryId = null;

        /// <summary>
        /// The run.
        /// Limits: 1 to 64 letters, digits, _, -.
        /// </summary>
        [JsonRequired]
        [JsonPropertyOrder(-7)]
        public string RunId
        {
            get { return _RunId; }
            set { _RunId = RunnerGuard.Id(value); }
        }

        /// <summary>
        /// Lease the message belongs to.
        /// Minimum 1. Default 1.
        /// </summary>
        [JsonRequired]
        [JsonPropertyOrder(-6)]
        public long LeaseEpoch
        {
            get { return _LeaseEpoch; }
            set { _LeaseEpoch = RunnerGuard.Range(value, 1, Int64.MaxValue); }
        }

        /// <summary>
        /// Position in the run, rising by 1 over all sequenced messages of the lease.
        /// Minimum 1. Default 1.
        /// </summary>
        [JsonRequired]
        [JsonPropertyOrder(-5)]
        public long Sequence
        {
            get { return _Sequence; }
            set { _Sequence = RunnerGuard.Range(value, 1, RunnerProtocol.MaxSequence); }
        }

        /// <summary>
        /// Deduplication key: run id, lease epoch and sequence joined with colons. Built from them when not set.
        /// Limits: at most 128 characters; must match the other three.
        /// </summary>
        [JsonRequired]
        [JsonPropertyOrder(-4)]
        public string DeliveryId
        {
            get { return _DeliveryId ?? BuildDeliveryId(); }
            set { _DeliveryId = RunnerGuard.Text(value, 128); }
        }

        /// <inheritdoc />
        public override void Validate()
        {
            base.Validate();
            RunnerGuard.Required(RunId, "runId");
            if (!String.Equals(DeliveryId, BuildDeliveryId(), StringComparison.Ordinal))
                throw new RunnerProtocolException(RunnerErrorCodes.InvalidMessage, "deliveryId must be runId:leaseEpoch:sequence.");
        }

        private string BuildDeliveryId()
        {
            return RunId + ":" + LeaseEpoch.ToString(CultureInfo.InvariantCulture) + ":" + Sequence.ToString(CultureInfo.InvariantCulture);
        }
    }
}
