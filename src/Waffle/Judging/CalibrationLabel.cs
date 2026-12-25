namespace Waffle.Judging
{
    /// <summary>
    /// One human-labeled verdict for judge calibration. Written by a person, never generated.
    /// </summary>
    public class CalibrationLabel
    {
        private string _Id = "";
        private string _Criterion = "";
        private string _Context = "";
        private string _Response = "";

        /// <summary>
        /// Label id.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// Criterion.
        /// </summary>
        public string Criterion
        {
            get { return _Criterion; }
            set { _Criterion = value ?? ""; }
        }

        /// <summary>
        /// Source material.
        /// </summary>
        public string Context
        {
            get { return _Context; }
            set { _Context = value ?? ""; }
        }

        /// <summary>
        /// Response being graded.
        /// </summary>
        public string Response
        {
            get { return _Response; }
            set { _Response = value ?? ""; }
        }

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
