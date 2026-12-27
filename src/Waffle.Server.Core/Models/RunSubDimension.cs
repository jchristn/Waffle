namespace Waffle.Server.Core.Models
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json;

    /// <summary>
    /// Result of one sub-dimension.
    /// </summary>
    public class RunSubDimension : IEntity
    {
        private string _Id = Ids.New(Ids.RunSubDimension);
        private string _TenantId = "";
        private string _RunId = "";
        private int _Position = 0;
        private string _Dimension = "";
        private string _SubDimension = "";
        private double? _Score = null;
        private double? _Low = null;
        private double? _High = null;
        private int _Cases = 0;
        private int _PlannedCases = 0;
        private int _CompletedCases = 0;
        private int _Trials = 0;
        private double? _TrapScore = null;
        private double? _ControlScore = null;
        private string _Confidence = "";
        private List<string> _ConfidenceReasons = new List<string>();
        private Dictionary<string, double> _Metrics = new Dictionary<string, double>();
        private JsonElement? _Curve = null;
        private JsonElement? _Grid = null;
        private JsonElement? _Calibration = null;
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>rsd_</c>.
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
        /// Sub-dimension id.
        /// </summary>
        public string SubDimension
        {
            get { return _SubDimension; }
            set { _SubDimension = Require.NotBlank(value); }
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
        /// Whether there are too few cases for a firm score.
        /// </summary>
        public bool Indicative { get; set; } = false;

        /// <summary>
        /// Score on trap cases.
        /// </summary>
        public double? TrapScore
        {
            get { return _TrapScore; }
            set { _TrapScore = Require.Fraction(value); }
        }

        /// <summary>
        /// Score on control cases.
        /// </summary>
        public double? ControlScore
        {
            get { return _ControlScore; }
            set { _ControlScore = Require.Fraction(value); }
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
        /// Extra measurements by name.
        /// </summary>
        public Dictionary<string, double> Metrics
        {
            get { return _Metrics; }
            set { _Metrics = Require.NoNulls(value); }
        }

        /// <summary>
        /// Score by size or position, as in the report.
        /// </summary>
        public JsonElement? Curve
        {
            get { return _Curve; }
            set { _Curve = Require.Json(value); }
        }

        /// <summary>
        /// Score by size and position, as in the report.
        /// </summary>
        public JsonElement? Grid
        {
            get { return _Grid; }
            set { _Grid = Require.Json(value); }
        }

        /// <summary>
        /// Calibration measurements, as in the report.
        /// </summary>
        public JsonElement? Calibration
        {
            get { return _Calibration; }
            set { _Calibration = Require.Json(value); }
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
