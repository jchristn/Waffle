namespace Waffle.Server.Core.Models
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Result of one dimension.
    /// </summary>
    public class RunDimension : IEntity
    {
        private string _Id = Ids.New(Ids.RunDimension);
        private string _TenantId = "";
        private string _RunId = "";
        private int _Position = 0;
        private string _Dimension = "";
        private string _Name = "";
        private double? _Score = null;
        private double? _Low = null;
        private double? _High = null;
        private int _Cases = 0;
        private int _PlannedCases = 0;
        private int _CompletedCases = 0;
        private int _Trials = 0;
        private long _ChecksTotal = 0;
        private long _ChecksPassed = 0;
        private long _ChecksDeterministic = 0;
        private long _ChecksJudged = 0;
        private long _ChecksNotGraded = 0;
        private int _Errors = 0;
        private int _NotApplicable = 0;
        private string _Confidence = "";
        private List<string> _ConfidenceReasons = new List<string>();
        private double? _TrialAgreement = null;
        private double? _ParaphraseSpread = null;
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>rdm_</c>.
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
        /// Dimension id.
        /// </summary>
        public string Dimension
        {
            get { return _Dimension; }
            set { _Dimension = Require.NotBlank(value); }
        }

        /// <summary>
        /// Dimension name.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = value ?? ""; }
        }

        /// <summary>
        /// Score, 0 to 1. Null when nothing was graded.
        /// </summary>
        public double? Score
        {
            get { return _Score; }
            set { _Score = Require.Fraction(value); }
        }

        /// <summary>
        /// Lower bound of the interval.
        /// </summary>
        public double? Low
        {
            get { return _Low; }
            set { _Low = Require.Fraction(value); }
        }

        /// <summary>
        /// Upper bound of the interval.
        /// </summary>
        public double? High
        {
            get { return _High; }
            set { _High = Require.Fraction(value); }
        }

        /// <summary>
        /// Graded cases.
        /// </summary>
        public int Cases
        {
            get { return _Cases; }
            set { _Cases = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Cases the run is to run, without those that do not apply.
        /// </summary>
        public int PlannedCases
        {
            get { return _PlannedCases; }
            set { _PlannedCases = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Planned cases whose trials have all ended.
        /// </summary>
        public int CompletedCases
        {
            get { return _CompletedCases; }
            set { _CompletedCases = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Graded trials.
        /// </summary>
        public int Trials
        {
            get { return _Trials; }
            set { _Trials = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Checks.
        /// </summary>
        public long ChecksTotal
        {
            get { return _ChecksTotal; }
            set { _ChecksTotal = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Checks passed.
        /// </summary>
        public long ChecksPassed
        {
            get { return _ChecksPassed; }
            set { _ChecksPassed = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Checks graded mechanically.
        /// </summary>
        public long ChecksDeterministic
        {
            get { return _ChecksDeterministic; }
            set { _ChecksDeterministic = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Checks graded by a judge.
        /// </summary>
        public long ChecksJudged
        {
            get { return _ChecksJudged; }
            set { _ChecksJudged = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Checks that could not be graded.
        /// </summary>
        public long ChecksNotGraded
        {
            get { return _ChecksNotGraded; }
            set { _ChecksNotGraded = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials that ended in an error.
        /// </summary>
        public int Errors
        {
            get { return _Errors; }
            set { _Errors = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Cases that did not apply.
        /// </summary>
        public int NotApplicable
        {
            get { return _NotApplicable; }
            set { _NotApplicable = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// <c>high</c>, <c>medium</c>, <c>low</c> or <c>insufficient</c>.
        /// </summary>
        public string Confidence
        {
            get { return _Confidence; }
            set { _Confidence = value ?? ""; }
        }

        /// <summary>
        /// Rules behind the confidence label.
        /// </summary>
        public List<string> ConfidenceReasons
        {
            get { return _ConfidenceReasons; }
            set { _ConfidenceReasons = Require.NoNulls(value); }
        }

        /// <summary>
        /// Share of cases whose trials agree.
        /// </summary>
        public double? TrialAgreement
        {
            get { return _TrialAgreement; }
            set { _TrialAgreement = Require.Fraction(value); }
        }

        /// <summary>
        /// Spread of scores between paraphrases.
        /// </summary>
        public double? ParaphraseSpread
        {
            get { return _ParaphraseSpread; }
            set { _ParaphraseSpread = Require.Fraction(value); }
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
