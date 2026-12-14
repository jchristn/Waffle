namespace Waffle.Judging
{
    /// <summary>
    /// One human-labeled verdict for judge calibration. Written by a person, never generated.
    /// </summary>
    public class CalibrationLabel
    {
        /// <summary>
        /// Label id.
        /// </summary>
        public string Id { get; set; } = "";

        /// <summary>
        /// Criterion.
        /// </summary>
        public string Criterion { get; set; } = "";

        /// <summary>
        /// Source material.
        /// </summary>
        public string Context { get; set; } = "";

        /// <summary>
        /// Response being graded.
        /// </summary>
        public string Response { get; set; } = "";

        /// <summary>
        /// The person's verdict: true when the response meets the criterion.
        /// </summary>
        public bool HumanVerdict { get; set; } = false;

        /// <summary>
        /// Who labeled it.
        /// </summary>
        public string? Labeler { get; set; }
    }
}
