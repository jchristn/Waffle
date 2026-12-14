namespace Waffle.Reporting
{
    using System.Collections.Generic;

    /// <summary>
    /// The dimension selection of a run.
    /// </summary>
    public class SelectionInfo
    {
        /// <summary>
        /// Selection as given, for example "full,-writing".
        /// </summary>
        public string Requested { get; set; } = "";

        /// <summary>
        /// Dimensions evaluated.
        /// </summary>
        public List<string> Dimensions { get; set; } = new List<string>();

        /// <summary>
        /// Sub-dimensions evaluated, when the selection named sub-dimensions or templates; empty means all.
        /// </summary>
        public List<string> SubDimensions { get; set; } = new List<string>();
    }
}
