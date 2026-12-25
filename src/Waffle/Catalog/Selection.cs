namespace Waffle.Catalog
{
    using System.Collections.Generic;

    /// <summary>
    /// A parsed dimension selection.
    /// </summary>
    public class Selection
    {
        private string _Requested = "";
        private List<string> _Dimensions = new List<string>();
        private List<string> _Templates = new List<string>();
        private List<string> _SubDimensions = new List<string>();

        /// <summary>
        /// The selection as given.
        /// </summary>
        public string Requested
        {
            get { return _Requested; }
            set { _Requested = value ?? ""; }
        }

        /// <summary>
        /// Dimensions with at least one selected template, in catalog order.
        /// </summary>
        public List<string> Dimensions
        {
            get { return _Dimensions; }
            set { _Dimensions = value ?? new List<string>(); }
        }

        /// <summary>
        /// Selected template ids.
        /// </summary>
        public List<string> Templates
        {
            get { return _Templates; }
            set { _Templates = value ?? new List<string>(); }
        }

        /// <summary>
        /// Sub-dimensions named explicitly in the selection (empty when only whole dimensions were named).
        /// </summary>
        public List<string> SubDimensions
        {
            get { return _SubDimensions; }
            set { _SubDimensions = value ?? new List<string>(); }
        }
    }
}
