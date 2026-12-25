namespace Waffle
{
    using System;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// An event raised during a run.
    /// </summary>
    public class TrialEvent
    {
        private string _CaseId = "";
        private string _Dimension = "";
        private int _Trial = 1;
        private int? _Attempt = null;
        private int? _MaxRetries = null;
        private SubjectFailureEnum? _Failure = null;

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

        /// <summary>
        /// Number of the retry that follows, for Retry events, or null. Minimum 1. Default null.
        /// </summary>
        public int? Attempt
        {
            get { return _Attempt; }
            set { _Attempt = value < 1 ? 1 : value; }
        }

        /// <summary>
        /// Most retries of the request, for Retry events, or null. Minimum 0. Default null.
        /// </summary>
        public int? MaxRetries
        {
            get { return _MaxRetries; }
            set { _MaxRetries = value < 0 ? 0 : value; }
        }

        /// <summary>
        /// Error of the request alone, without the words around it, for Retry and Error events, or null. No secrets. Default null.
        /// </summary>
        public string? Error { get; set; }

        /// <summary>
        /// Kind of failure, for Retry and Error events, or null when it is not known. Default null.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not a known value.</exception>
        public SubjectFailureEnum? Failure
        {
            get { return _Failure; }
            set { _Failure = value == null ? null : Guard.Defined(value.Value); }
        }
    }
}
