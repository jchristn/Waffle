namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;

    /// <summary>
    /// How an answer compares with the expected findings and verdicts.
    /// </summary>
    public class PackReplyResult
    {
        private List<string> _Matched = new List<string>();
        private List<string> _Missed = new List<string>();
        private List<string> _WrongFindings = new List<string>();
        private string _Reason = "";

        /// <summary>
        /// Whether it passes.
        /// </summary>
        public bool Passed { get; set; } = false;

        /// <summary>
        /// Ids of the findings that it names.
        /// </summary>
        public List<string> Matched
        {
            get { return _Matched; }
            set { _Matched = Require.NoNulls(value); }
        }

        /// <summary>
        /// Ids of the findings that it does not name.
        /// </summary>
        public List<string> Missed
        {
            get { return _Missed; }
            set { _Missed = Require.NoNulls(value); }
        }

        /// <summary>
        /// Findings of the answer that are not expected.
        /// </summary>
        public List<string> WrongFindings
        {
            get { return _WrongFindings; }
            set { _WrongFindings = Require.NoNulls(value); }
        }

        /// <summary>
        /// Verdict of the answer. Null when it has none or none is expected.
        /// </summary>
        public string? Verdict { get; set; }

        /// <summary>
        /// Why it passes or not, in English.
        /// </summary>
        public string Reason
        {
            get { return _Reason; }
            set { _Reason = value ?? ""; }
        }
    }
}
