namespace Waffle.Packs
{
    /// <summary>
    /// What a verdict reader found.
    /// </summary>
    public class PackVerdictReading
    {
        private string? _Verdict = null;

        /// <summary>
        /// The verdict, or null when the output has none. It is compared with the pack's words without regard to case, and
        /// spaces, dashes and underscores are the same. A blank text becomes null.
        /// </summary>
        public string? Verdict
        {
            get { return _Verdict; }
            set { _Verdict = string.IsNullOrWhiteSpace(value) ? null : value.Trim(); }
        }

        /// <summary>
        /// The output without the lines that are neither prose nor findings, such as the verdict line. Null uses the output
        /// as it is.
        /// </summary>
        public string? Findings { get; set; }
    }
}
