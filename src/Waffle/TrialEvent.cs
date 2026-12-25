namespace Waffle
{
    using Waffle.Reporting;

    /// <summary>
    /// An event raised during a run.
    /// </summary>
    public class TrialEvent
    {
        private string _CaseId = "";
        private string _Dimension = "";
        private int _Trial = 1;

        /// <summary>
        /// Case id.
        /// </summary>
        public string CaseId
        {
            get { return _CaseId; }
            set { _CaseId = value ?? ""; }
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
        /// Trial number.
        /// </summary>
        public int Trial
        {
            get { return _Trial; }
            set { _Trial = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Trial result, for TrialGraded and Error events.
        /// </summary>
        public TrialResult? Result { get; set; }

        /// <summary>
        /// Retry or error message, no secrets.
        /// </summary>
        public string? Message { get; set; }
    }
}
