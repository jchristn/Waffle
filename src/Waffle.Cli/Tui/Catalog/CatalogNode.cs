namespace Waffle.Cli.Tui.Catalog
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A node of the templates tree: the root, a dimension or a template.
    /// </summary>
    public class CatalogNode
    {
        private string _Id = "";
        private string _Label = "";
        private List<CatalogNode> _Children = new List<CatalogNode>();

        /// <summary>
        /// Node id: "" for the root, the dimension id, or the template id.
        /// Not null.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Display text.
        /// Not null.
        /// </summary>
        public string Label
        {
            get { return _Label; }
            set { _Label = CliGuard.NotNull(value); }
        }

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
        /// Not null, and without null items.
        /// </summary>
        public List<CatalogNode> Children
        {
            get { return _Children; }
            set { _Children = CliGuard.NoNulls(value); }
        }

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
