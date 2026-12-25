namespace Waffle.Judging
{
    using System.Collections.Generic;

    /// <summary>
    /// A judge calibration label file.
    /// </summary>
    public class CalibrationLabelFile
    {
        private int _SchemaVersion = 1;
        private List<CalibrationLabel> _Labels = new List<CalibrationLabel>();

        /// <summary>
        /// Format version.
        /// </summary>
        public int SchemaVersion
        {
            get { return _SchemaVersion; }
            set { _SchemaVersion = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Description.
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// Labels.
        /// </summary>
        public List<CalibrationLabel> Labels
        {
            get { return _Labels; }
            set { _Labels = value ?? new List<CalibrationLabel>(); }
        }
    }
}
