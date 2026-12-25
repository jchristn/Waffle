namespace Waffle.Reporting
{
    using System.Collections.Generic;

    /// <summary>
    /// The dimension selection of a run.
    /// </summary>
    public class SelectionInfo
    {
        private string _Requested = "";
        private List<string> _Dimensions = new List<string>();
        private List<string> _SubDimensions = new List<string>();

        /// <summary>
        /// Selection as given, for example "full,-writing".
        /// </summary>
        public string Requested
        {
            get { return _Requested; }
            set { _Requested = value ?? ""; }
        }

        /// <summary>
        /// Dimensions evaluated.
        /// </summary>
        public List<string> Dimensions
        {
            get { return _Dimensions; }
            set { _Dimensions = value ?? new List<string>(); }
        }

        /// <summary>
        /// Sub-dimensions evaluated, when the selection named sub-dimensions or templates; empty means all.
        /// </summary>
        public List<string> SubDimensions
        {
            get { return _SubDimensions; }
            set { _SubDimensions = value ?? new List<string>(); }
        }
    }
}
