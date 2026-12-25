namespace Waffle.Server.Core.Models
{
    using System;

    /// <summary>
    /// A conversation within a trial.
    /// </summary>
    public class TrialSession : IEntity
    {
        private string _Id = Ids.New(Ids.TrialSession);
        private string _TenantId = "";
        private string _RunId = "";
        private string _TrialId = "";
        private int _SessionIndex = 0;
        private int _MessageCount = 0;
        private int _TurnCount = 0;
        private int _ToolCallCount = 0;
        private int _MalformedCalls = 0;
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>tss_</c>.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = Require.NotBlank(value); }
        }

        /// <summary>
        /// Tenant.
        /// </summary>
        public string TenantId
        {
            get { return _TenantId; }
            set { _TenantId = Require.NotBlank(value); }
        }

        /// <summary>
        /// Run.
        /// </summary>
        public string RunId
        {
            get { return _RunId; }
            set { _RunId = Require.NotBlank(value); }
        }

        /// <summary>
        /// Trial.
        /// </summary>
        public string TrialId
        {
            get { return _TrialId; }
            set { _TrialId = Require.NotBlank(value); }
        }

        /// <summary>
        /// Order within the trial, from 0.
        /// </summary>
        public int SessionIndex
        {
            get { return _SessionIndex; }
            set { _SessionIndex = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Messages.
        /// </summary>
        public int MessageCount
        {
            get { return _MessageCount; }
            set { _MessageCount = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Turns.
        /// </summary>
        public int TurnCount
        {
            get { return _TurnCount; }
            set { _TurnCount = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Tool calls.
        /// </summary>
        public int ToolCallCount
        {
            get { return _ToolCallCount; }
            set { _ToolCallCount = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Tool calls that could not be read.
        /// </summary>
        public int MalformedCalls
        {
            get { return _MalformedCalls; }
            set { _MalformedCalls = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether the tool loop hit its limit.
        /// </summary>
        public bool IterationLimitReached { get; set; } = false;

        /// <summary>
        /// Conversation as JSON.
        /// </summary>
        public string? TranscriptPayloadId { get; set; }

        /// <summary>
        /// When the record was created.
        /// </summary>
        public DateTime CreatedUtc
        {
            get { return _CreatedUtc; }
            set { _CreatedUtc = Require.Utc(value); }
        }
    }
}
