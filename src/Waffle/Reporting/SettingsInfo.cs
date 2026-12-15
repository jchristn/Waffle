namespace Waffle.Reporting
{
    /// <summary>
    /// Run settings recorded in a report.
    /// </summary>
    public class SettingsInfo
    {
        /// <summary>
        /// Fixed variants per template, or 0 when cases were generated up to case targets.
        /// </summary>
        public int Variants { get; set; } = 3;

        /// <summary>
        /// Minimum distinct applicable cases per dimension the run aimed for, or null when Variants was fixed.
        /// </summary>
        public int? MinCasesPerDimension { get; set; }

        /// <summary>
        /// Minimum distinct applicable cases per sub-dimension the run aimed for, or null when Variants was fixed.
        /// </summary>
        public int? MinCasesPerSubDimension { get; set; }

        /// <summary>
        /// How cases were generated, for example "at least 60 cases per dimension" or "variants 3".
        /// </summary>
        /// <returns>Text.</returns>
        public string DescribeCases()
        {
            if (MinCasesPerDimension == null) return "variants " + Variants.ToString(System.Globalization.CultureInfo.InvariantCulture);
            string ret = "at least " + MinCasesPerDimension.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) + " cases per dimension";
            if (MinCasesPerSubDimension != null && MinCasesPerSubDimension.Value > 0)
                ret += " and " + MinCasesPerSubDimension.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) + " per sub-dimension";
            return ret;
        }

        /// <summary>
        /// Trials per case.
        /// </summary>
        public int Trials { get; set; } = 3;

        /// <summary>
        /// Seed.
        /// </summary>
        public int Seed { get; set; } = 0;

        /// <summary>
        /// Bootstrap resamples.
        /// </summary>
        public int BootstrapResamples { get; set; } = 2000;

        /// <summary>
        /// Error rate above which the run is incomplete.
        /// </summary>
        public double MaxErrorRate { get; set; } = 0.05;

        /// <summary>
        /// Upper bound for long-context cases, in estimated tokens.
        /// </summary>
        public int MaxContextTokens { get; set; } = 32768;

        /// <summary>
        /// Tool loop limit per episode.
        /// </summary>
        public int MaxToolIterations { get; set; } = 12;

        /// <summary>
        /// Trials in flight.
        /// </summary>
        public int Concurrency { get; set; } = 4;

        /// <summary>
        /// Compliance threshold for the capacity knee.
        /// </summary>
        public double CapacityThreshold { get; set; } = 0.9;

        /// <summary>
        /// Transcript retention: none, failed or all.
        /// </summary>
        public string Transcripts { get; set; } = "failed";

        /// <summary>
        /// Run label.
        /// </summary>
        public string? Label { get; set; }
    }
}
