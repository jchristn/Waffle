namespace Waffle.Reporting
{
    using System.Collections.Generic;

    /// <summary>
    /// The judge as recorded in a report.
    /// </summary>
    public class ReportJudge
    {
        /// <summary>
        /// Judge model.
        /// </summary>
        public string Model { get; set; } = "";

        /// <summary>
        /// Judge provider.
        /// </summary>
        public string? Provider { get; set; }

        /// <summary>
        /// Judge endpoint.
        /// </summary>
        public string? Endpoint { get; set; }

        /// <summary>
        /// Model family of the judge.
        /// </summary>
        public string? Family { get; set; }

        /// <summary>
        /// Cohen's kappa from a supplied calibration file, or null when uncalibrated.
        /// </summary>
        public double? Kappa { get; set; }

        /// <summary>
        /// Warnings, for example a judge from the same family as the subject.
        /// </summary>
        public List<string> Warnings { get; set; } = new List<string>();
    }
}
