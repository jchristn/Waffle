namespace Waffle.Server.Core.Models
{
    using System;

    /// <summary>
    /// One user turn and the reply to it.
    /// </summary>
    public class Turn : IEntity
    {
        private string _Id = Ids.New(Ids.Turn);
        private string _TenantId = "";
        private string _RunId = "";
        private string _TrialId = "";
        private string _SessionId = "";
        private int _TurnIndex = 0;
        private int _InputChars = 0;
        private int _OutputChars = 0;
        private int _ToolSteps = 0;
        private double? _StartOffsetMs = null;
        private double? _DurationMs = null;
        private double? _ModelMs = null;
        private double? _ToolMs = null;
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>trn_</c>.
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
        /// Session.
        /// </summary>
        public string SessionId
        {
            get { return _SessionId; }
            set { _SessionId = Require.NotBlank(value); }
        }

        /// <summary>
        /// Order within the session, from 0.
        /// </summary>
        public int TurnIndex
        {
            get { return _TurnIndex; }
            set { _TurnIndex = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Characters of the message.
        /// </summary>
        public int InputChars
        {
            get { return _InputChars; }
            set { _InputChars = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Characters of the reply.
        /// </summary>
        public int OutputChars
        {
            get { return _OutputChars; }
            set { _OutputChars = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Tool steps.
        /// </summary>
        public int ToolSteps
        {
            get { return _ToolSteps; }
            set { _ToolSteps = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Milliseconds from the start of the run.
        /// </summary>
        public double? StartOffsetMs
        {
            get { return _StartOffsetMs; }
            set { _StartOffsetMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Duration.
        /// </summary>
        public double? DurationMs
        {
            get { return _DurationMs; }
            set { _DurationMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Time the model took to respond, waits inside Waffle left out.
        /// </summary>
        public double? ModelMs
        {
            get { return _ModelMs; }
            set { _ModelMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Time in tools.
        /// </summary>
        public double? ToolMs
        {
            get { return _ToolMs; }
            set { _ToolMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether the tool loop hit its limit.
        /// </summary>
        public bool IterationLimitReached { get; set; } = false;

        /// <summary>
        /// Message.
        /// </summary>
        public string? InputPayloadId { get; set; }

        /// <summary>
        /// Reply.
        /// </summary>
        public string? OutputPayloadId { get; set; }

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
