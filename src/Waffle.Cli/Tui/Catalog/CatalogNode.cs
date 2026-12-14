namespace Waffle.Cli.Tui.Catalog
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A node of the templates tree: the root, a dimension or a template.
    /// </summary>
    public class CatalogNode
    {
        /// <summary>
        /// Node id: "" for the root, the dimension id, or the template id.
        /// </summary>
        public string Id { get; set; } = "";

        /// <summary>
        /// Display text.
        /// </summary>
        public string Label { get; set; } = "";

        /// <summary>
        /// Dimension id (for dimension and template nodes).
        /// </summary>
        public string? Dimension { get; set; }

        /// <summary>
        /// The template, for template nodes.
        /// </summary>
        public CatalogTemplate? Template { get; set; }

        /// <summary>
        /// Children.
        /// </summary>
        public List<CatalogNode> Children { get; set; } = new List<CatalogNode>();

        /// <summary>
        /// True for a template node.
        /// </summary>
        public bool IsTemplate
        {
            get { return Template != null; }
        }

        /// <summary>
        /// True for a dimension node.
        /// </summary>
        public bool IsDimension
        {
            get { return Template == null && !String.IsNullOrEmpty(Dimension); }
        }
    }
}
