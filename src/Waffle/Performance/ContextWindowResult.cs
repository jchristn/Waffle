namespace Waffle.Performance
{
    using System.Collections.Generic;

    /// <summary>
    /// Result of the context-window probe.
    /// </summary>
    public class ContextWindowResult
    {
        private int _ConfiguredTokens = 0;
        private string _ConfiguredOrigin = "";
        private int? _ReportedTokens = null;
        private ContextWindowKindEnum? _ReportedKind = null;
        private ContextComparisonEnum _Comparison = ContextComparisonEnum.NotReported;
        private List<ContextWindowFinding> _Findings = new List<ContextWindowFinding>();

        /// <summary>
        /// The configured maxContextTokens. Minimum 0; a lower number becomes 0.
        /// </summary>
        public int ConfiguredTokens
        {
            get { return _ConfiguredTokens; }
            set { _ConfiguredTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Where the configured value came from, for example "default" or "step performance".
        /// Not null.
        /// </summary>
        public string ConfiguredOrigin
        {
            get { return _ConfiguredOrigin; }
            set { _ConfiguredOrigin = Guard.NotNull(value); }
        }

        /// <summary>
        /// The limit the endpoint reported, or null. Minimum 0; a lower number becomes 0.
        /// </summary>
        public int? ReportedTokens
        {
            get { return _ReportedTokens; }
            set { _ReportedTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// What the reported limit means, or null.
        /// </summary>
        public ContextWindowKindEnum? ReportedKind
        {
            get { return _ReportedKind; }
            set { _ReportedKind = value == null ? null : Guard.Defined(value.Value); }
        }

        /// <summary>
        /// Where the reported limit was read, or null.
        /// </summary>
        public string? ReportedSource { get; set; }

        /// <summary>
        /// Comparison of the two. Default NotReported.
        /// </summary>
        public ContextComparisonEnum Comparison
        {
            get { return _Comparison; }
            set { _Comparison = Guard.Defined(value); }
        }

        /// <summary>
        /// Every size the endpoint reported.
        /// Not null, contains no null.
        /// </summary>
        public List<ContextWindowFinding> Findings
        {
            get { return _Findings; }
            set { _Findings = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Why there is no reported limit, or null.
        /// </summary>
        public string? Reason { get; set; }
    }
}
