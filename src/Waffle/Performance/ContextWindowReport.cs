namespace Waffle.Performance
{
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Reporting;

    /// <summary>
    /// Every context size an endpoint reported for a model.
    /// </summary>
    public class ContextWindowReport
    {
        private List<ContextWindowFinding> _Findings = new List<ContextWindowFinding>();

        /// <summary>
        /// Findings in the order they were read.
        /// Not null, contains no null.
        /// </summary>
        public List<ContextWindowFinding> Findings
        {
            get { return _Findings; }
            set { _Findings = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Why nothing was found, or null.
        /// </summary>
        public string? Reason { get; set; }

        /// <summary>
        /// Code and values of the reason, so that a program can show it in another language, or null when it is only text.
        /// It counts only while its text is the reason.
        /// </summary>
        public ReportMessage? Message { get; set; }

        /// <summary>
        /// The finding to rely on: the strongest kind, and the smallest size of that kind.
        /// </summary>
        /// <returns>Finding, or null when there is none.</returns>
        public ContextWindowFinding? Effective()
        {
            return Findings.OrderBy(f => f.Kind).ThenBy(f => f.Tokens).FirstOrDefault();
        }
    }
}
