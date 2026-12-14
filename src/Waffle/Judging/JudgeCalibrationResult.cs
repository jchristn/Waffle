namespace Waffle.Judging
{
    using System.Collections.Generic;

    /// <summary>
    /// Agreement between a judge and human labels.
    /// </summary>
    public class JudgeCalibrationResult
    {
        /// <summary>
        /// Judge model.
        /// </summary>
        public string JudgeModel { get; set; } = "";

        /// <summary>
        /// Labels graded.
        /// </summary>
        public int Labels { get; set; } = 0;

        /// <summary>
        /// Labels where judge and human agree.
        /// </summary>
        public int Agreements { get; set; } = 0;

        /// <summary>
        /// Labels the judge could not grade.
        /// </summary>
        public int Errors { get; set; } = 0;

        /// <summary>
        /// Cohen's kappa, or null when undefined.
        /// </summary>
        public double? Kappa { get; set; }

        /// <summary>
        /// Raw agreement rate.
        /// </summary>
        public double? Agreement { get; set; }

        /// <summary>
        /// True when kappa is at least the threshold (default 0.6).
        /// </summary>
        public bool Calibrated { get; set; } = false;

        /// <summary>
        /// Label ids where the judge disagreed.
        /// </summary>
        public List<string> Disagreements { get; set; } = new List<string>();
    }
}
