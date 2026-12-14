namespace Waffle.Catalog
{
    using System.Collections.Generic;

    /// <summary>
    /// A parsed dimension selection.
    /// </summary>
    public class Selection
    {
        /// <summary>
        /// The selection as given.
        /// </summary>
        public string Requested { get; set; } = "";

        /// <summary>
        /// Dimensions with at least one selected template, in catalog order.
        /// </summary>
        public List<string> Dimensions { get; set; } = new List<string>();

        /// <summary>
        /// Selected template ids.
        /// </summary>
        public List<string> Templates { get; set; } = new List<string>();

        /// <summary>
        /// Sub-dimensions named explicitly in the selection (empty when only whole dimensions were named).
        /// </summary>
        public List<string> SubDimensions { get; set; } = new List<string>();
    }
}
