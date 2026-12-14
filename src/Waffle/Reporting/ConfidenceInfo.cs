namespace Waffle.Reporting
{
    using System.Collections.Generic;

    /// <summary>
    /// A confidence label and the reasons it is not higher.
    /// </summary>
    public class ConfidenceInfo
    {
        /// <summary>
        /// Confidence label.
        /// </summary>
        public ConfidenceLabelEnum Label { get; set; } = ConfidenceLabelEnum.Insufficient;

        /// <summary>
        /// Why the label is not higher.
        /// </summary>
        public List<string> Reasons { get; set; } = new List<string>();
    }
}
