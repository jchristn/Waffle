namespace Waffle.Server.Core.Models
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Something worth noting during a run.
    /// </summary>
    public class RunEvent : IEntity
    {
        private string _Id = Ids.New(Ids.RunEvent);
        private string _TenantId = "";
        private string _RunId = "";
        private long _Sequence = 0;
        private string _Kind = "";
        private string _Severity = "";
        private Dictionary<string, string> _Parameters = new Dictionary<string, string>();
        private double? _OffsetMs = null;
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>evt_</c>.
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
        /// Rising number within the run.
        /// </summary>
        public long Sequence
        {
            get { return _Sequence; }
            set { _Sequence = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// <c>state</c>, <c>retry</c>, <c>limit</c>, <c>pause</c>, <c>warning</c>, <c>error</c>, <c>linkLost</c> or <c>resumed</c>.
        /// </summary>
        public string Kind
        {
            get { return _Kind; }
            set { _Kind = Require.NotBlank(value); }
        }

        /// <summary>
        /// <c>info</c>, <c>warning</c> or <c>error</c>.
        /// </summary>
        public string Severity
        {
            get { return _Severity; }
            set { _Severity = value ?? ""; }
        }

        /// <summary>
        /// Stable code for translation.
        /// </summary>
        public string? Code { get; set; }

        /// <summary>
        /// English message.
        /// </summary>
        public string? Message { get; set; }

        /// <summary>
        /// Values for the translated message.
        /// </summary>
        public Dictionary<string, string> Parameters
        {
            get { return _Parameters; }
            set { _Parameters = Require.NoNulls(value); }
        }

        /// <summary>
        /// Case.
        /// </summary>
        public string? CaseId { get; set; }

        /// <summary>
        /// Trial.
        /// </summary>
        public string? TrialId { get; set; }

        /// <summary>
        /// Milliseconds from the start of the run.
        /// </summary>
        public double? OffsetMs
        {
            get { return _OffsetMs; }
            set { _OffsetMs = Require.AtLeastZero(value); }
        }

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
