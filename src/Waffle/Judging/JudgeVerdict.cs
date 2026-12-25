namespace Waffle.Judging
{
    /// <summary>
    /// A judge's verdict on one criterion.
    /// </summary>
    public class JudgeVerdict
    {
        private string _Evidence = "";
        private string _Raw = "";

        /// <summary>
        /// True when the response meets the criterion.
        /// </summary>
        public bool Passed { get; set; } = false;

        /// <summary>
        /// Evidence quoted by the judge. Never null.
        /// </summary>
        public string Evidence
        {
            get { return _Evidence; }
            set { _Evidence = value ?? ""; }
        }

        /// <summary>
        /// Raw judge output, truncated, for inspection.
        /// </summary>
        public string Raw
        {
            get { return _Raw; }
            set { _Raw = value ?? ""; }
        }
    }
}
