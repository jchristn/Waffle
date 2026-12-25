namespace Waffle.Server.Core.Models
{
    using System;

    /// <summary>
    /// One file changed in a workspace.
    /// </summary>
    public class FileChange : IEntity
    {
        private string _Id = Ids.New(Ids.FileChange);
        private string _TenantId = "";
        private string _RunId = "";
        private string _TrialId = "";
        private int _Position = 0;
        private string _Path = "";
        private string _Operation = "";
        private long? _SizeBefore = null;
        private long? _SizeAfter = null;
        private int? _LinesBefore = null;
        private int? _LinesAfter = null;
        private int? _LinesAdded = null;
        private int? _LinesRemoved = null;
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>fch_</c>.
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
        public string? SessionId { get; set; }

        /// <summary>
        /// Order within the trial.
        /// </summary>
        public int Position
        {
            get { return _Position; }
            set { _Position = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Relative path.
        /// </summary>
        public string Path
        {
            get { return _Path; }
            set { _Path = Require.NotBlank(value); }
        }

        /// <summary>
        /// <c>created</c>, <c>modified</c> or <c>deleted</c>.
        /// </summary>
        public string Operation
        {
            get { return _Operation; }
            set { _Operation = value ?? ""; }
        }

        /// <summary>
        /// Size before.
        /// </summary>
        public long? SizeBefore
        {
            get { return _SizeBefore; }
            set { _SizeBefore = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Size after.
        /// </summary>
        public long? SizeAfter
        {
            get { return _SizeAfter; }
            set { _SizeAfter = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// SHA-256 before.
        /// </summary>
        public string? HashBefore { get; set; }

        /// <summary>
        /// SHA-256 after.
        /// </summary>
        public string? HashAfter { get; set; }

        /// <summary>
        /// Lines before.
        /// </summary>
        public int? LinesBefore
        {
            get { return _LinesBefore; }
            set { _LinesBefore = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Lines after.
        /// </summary>
        public int? LinesAfter
        {
            get { return _LinesAfter; }
            set { _LinesAfter = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether it starts with a byte order mark.
        /// </summary>
        public bool? ByteOrderMark { get; set; }

        /// <summary>
        /// <c>lf</c>, <c>crlf</c>, <c>mixed</c> or <c>none</c>.
        /// </summary>
        public string? LineEndings { get; set; }

        /// <summary>
        /// Content before.
        /// </summary>
        public string? BeforePayloadId { get; set; }

        /// <summary>
        /// Content after.
        /// </summary>
        public string? AfterPayloadId { get; set; }

        /// <summary>
        /// Payload with the difference as text, in the unified format, or null for a binary file or when it was not kept.
        /// </summary>
        public string? DiffPayloadId { get; set; }

        /// <summary>
        /// Lines added, or null when they are not known. Minimum 0.
        /// </summary>
        public int? LinesAdded
        {
            get { return _LinesAdded; }
            set { _LinesAdded = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Lines removed, or null when they are not known. Minimum 0.
        /// </summary>
        public int? LinesRemoved
        {
            get { return _LinesRemoved; }
            set { _LinesRemoved = Require.AtLeastZero(value); }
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
