namespace Waffle.Reporting
{
    using System.Collections.Generic;

    /// <summary>
    /// The judge as recorded in a report.
    /// </summary>
    public class ReportJudge
    {
        private string _Model = "";
        private double? _Kappa = null;
        private List<string> _Warnings = new List<string>();

        /// <summary>
        /// Judge model.
        /// </summary>
        public string Model
        {
            get { return _Model; }
            set { _Model = value ?? ""; }
        }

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
        public double? Kappa
        {
            get { return _Kappa; }
            set { _Kappa = Guard.Signed(value); }
        }

        /// <summary>
        /// Warnings, for example a judge from the same family as the subject.
        /// </summary>
        public List<string> Warnings
        {
            get { return _Warnings; }
            set { _Warnings = value ?? new List<string>(); }
        }

        /// <summary>
        /// Name under which a run profile chose the judge, or null for the run's own judge.
        /// </summary>
        public string? Name { get; set; }

        /// <summary>
        /// A copy that can be changed without changing the judge.
        /// </summary>
        /// <returns>New object.</returns>
        public ReportJudge Copy()
        {
            ReportJudge ret = (ReportJudge)MemberwiseClone();
            ret.Warnings = new List<string>(Warnings);
            return ret;
        }
    }
}
