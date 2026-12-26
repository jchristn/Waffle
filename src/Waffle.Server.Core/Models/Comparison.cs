namespace Waffle.Server.Core.Models
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json;
    using Waffle.Comparison;

    /// <summary>
    /// A stored comparison of two runs.
    /// </summary>
    public class Comparison : IEntity
    {
        private string _Id = Ids.New(Ids.Comparison);
        private string _TenantId = "";
        private string _Name = "";
        private string _BaselineRunId = "";
        private string _CandidateRunId = "";
        private double _Tolerance = ComparisonOptions.DefaultTolerance;
        private string _Result = "";
        private List<string> _Warnings = new List<string>();
        private JsonElement? _Report = null;
        private DateTime _UpdatedUtc = Require.Now();
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>cmp_</c>.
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
        /// Display name.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = Require.NotBlank(value); }
        }

        /// <summary>
        /// Run compared with.
        /// </summary>
        public string BaselineRunId
        {
            get { return _BaselineRunId; }
            set { _BaselineRunId = Require.NotBlank(value); }
        }

        /// <summary>
        /// Run under test.
        /// </summary>
        public string CandidateRunId
        {
            get { return _CandidateRunId; }
            set { _CandidateRunId = Require.NotBlank(value); }
        }

        /// <summary>
        /// Baseline it was made from.
        /// </summary>
        public string? BaselineId { get; set; }

        /// <summary>
        /// Largest drop that is not a regression. Default 0.02.
        /// </summary>
        public double Tolerance
        {
            get { return _Tolerance; }
            set { _Tolerance = Require.Fraction(value); }
        }

        /// <summary>
        /// Whether a dimension regressed.
        /// </summary>
        public bool Regression { get; set; } = false;

        /// <summary>
        /// Result from the report.
        /// </summary>
        public string Result
        {
            get { return _Result; }
            set { _Result = value ?? ""; }
        }

        /// <summary>
        /// Warnings, such as settings that differ.
        /// </summary>
        public List<string> Warnings
        {
            get { return _Warnings; }
            set { _Warnings = Require.NoNulls(value); }
        }

        /// <summary>
        /// Comparison report.
        /// </summary>
        public JsonElement? Report
        {
            get { return _Report; }
            set { _Report = Require.Json(value); }
        }

        /// <summary>
        /// Last change.
        /// </summary>
        public DateTime UpdatedUtc
        {
            get { return _UpdatedUtc; }
            set { _UpdatedUtc = Require.Utc(value); }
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
