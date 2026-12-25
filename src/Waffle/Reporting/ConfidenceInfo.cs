namespace Waffle.Reporting
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A confidence label and the reasons it is not higher.
    /// </summary>
    public class ConfidenceInfo
    {
        private List<string> _Reasons = new List<string>();
        private ConfidenceLabelEnum _Label = ConfidenceLabelEnum.Insufficient;

        /// <summary>
        /// Confidence label.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not a known value.</exception>
        public ConfidenceLabelEnum Label
        {
            get { return _Label; }
            set { _Label = Guard.Defined(value); }
        }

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
