namespace Waffle.Judging
{
    using System.Collections.Generic;

    /// <summary>
    /// A judge calibration label file.
    /// </summary>
    public class CalibrationLabelFile
    {
        /// <summary>
        /// Format version.
        /// </summary>
        public int SchemaVersion { get; set; } = 1;

        /// <summary>
        /// Description.
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// Labels.
        /// </summary>
        public List<CalibrationLabel> Labels { get; set; } = new List<CalibrationLabel>();
    }
}
