namespace Waffle.Server.Core.Models
{
    using System;

    /// <summary>
    /// One graded check of a trial.
    /// </summary>
    public class Check : IEntity, IContentRecord
    {
        private string _Id = Ids.New(Ids.Check);
        private string _TenantId = "";
        private string _RunId = "";
        private int _Position = 0;
        private string _TrialId = "";
        private string _CaseId = "";
        private string _Template = "";
        private string _Dimension = "";
        private string _SubDimension = "";
        private string _CheckKey = "";
        private string _Status = "";
        private string _Grader = "";
        private double? _Confidence = null;
        private double? _DurationMs = null;
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>chk_</c>.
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
        /// Order in the report.
        /// </summary>
        public int Position
        {
            get { return _Position; }
            set { _Position = Require.AtLeastZero(value); }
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
        /// Case record.
        /// </summary>
        public string CaseId
        {
            get { return _CaseId; }
            set { _CaseId = Require.NotBlank(value); }
        }

        /// <summary>
        /// Template id.
        /// </summary>
        public string Template
        {
            get { return _Template; }
            set { _Template = value ?? ""; }
        }

        /// <summary>
        /// Dimension id.
        /// </summary>
        public string Dimension
        {
            get { return _Dimension; }
            set { _Dimension = value ?? ""; }
        }

        /// <summary>
        /// Sub-dimension id.
        /// </summary>
        public string SubDimension
        {
            get { return _SubDimension; }
            set { _SubDimension = value ?? ""; }
        }

        /// <summary>
        /// Check id.
        /// </summary>
        public string CheckKey
        {
            get { return _CheckKey; }
            set { _CheckKey = Require.NotBlank(value); }
        }

        /// <summary>
        /// <c>passed</c>, <c>failed</c> or <c>notGraded</c>.
        /// </summary>
        public string Status
        {
            get { return _Status; }
            set { _Status = value ?? ""; }
        }

        /// <summary>
        /// Grader that decided it.
        /// </summary>
        public string Grader
        {
            get { return _Grader; }
            set { _Grader = value ?? ""; }
        }

        /// <summary>
        /// Whether a judge decided it.
        /// </summary>
        public bool Judged { get; set; } = false;

        /// <summary>
        /// Whether it is required to pass.
        /// </summary>
        public bool Required { get; set; } = false;

        /// <summary>
        /// Group it is scored in.
        /// </summary>
        public string? GroupName { get; set; }

        /// <summary>
        /// Confidence stated by the subject.
        /// </summary>
        public double? Confidence
        {
            get { return _Confidence; }
            set { _Confidence = Require.Fraction(value); }
        }

        /// <summary>
        /// Whether the subject answered.
        /// </summary>
        public bool? Answered { get; set; }

        /// <summary>
        /// Why it passed or failed.
        /// </summary>
        public string? Evidence { get; set; }

        /// <summary>
        /// Expected value.
        /// </summary>
        public string? Expected { get; set; }

        /// <summary>
        /// Observed value.
        /// </summary>
        public string? Observed { get; set; }

        /// <summary>
        /// Grading time.
        /// </summary>
        public double? DurationMs
        {
            get { return _DurationMs; }
            set { _DurationMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// When the record was created.
        /// </summary>
        public DateTime CreatedUtc
        {
            get { return _CreatedUtc; }
            set { _CreatedUtc = Require.Utc(value); }
        }

        /// <inheritdoc />
        public bool ContentWithheld { get; set; } = false;

        /// <inheritdoc />
        public void WithholdContent()
        {
            ContentWithheld = !String.IsNullOrEmpty(Evidence) || !String.IsNullOrEmpty(Expected) || !String.IsNullOrEmpty(Observed);
            Evidence = null;
            Expected = null;
            Observed = null;
        }
    }
}
