namespace Waffle.Reporting
{
    using System.Collections.Generic;

    /// <summary>
    /// A confidence label and the reasons it is not higher.
    /// </summary>
    public class ConfidenceInfo
    {
        private List<string> _Reasons = new List<string>();

        /// <summary>
        /// Confidence label.
        /// </summary>
        public ConfidenceLabelEnum Label { get; set; } = ConfidenceLabelEnum.Insufficient;

        /// <summary>
        /// Why the label is not higher.
        /// </summary>
        public List<string> Reasons
        {
            get { return _Reasons; }
            set { _Reasons = value ?? new List<string>(); }
        }
    }
}
