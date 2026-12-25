namespace Waffle.Cli.Tui.Screens
{
    using System.Collections.Generic;

    /// <summary>
    /// A node of the dimension selection tree: a dimension with its sub-dimensions.
    /// </summary>
    public class SelectionNode
    {
        private string _Id = "";
        private string _Label = "";
        private List<SelectionNode> _Children = new List<SelectionNode>();

        /// <summary>
        /// Dimension or sub-dimension id.
        /// Not null.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Text shown in the tree.
        /// Not null.
        /// </summary>
        public string Label
        {
            get { return _Label; }
            set { _Label = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Child nodes (sub-dimensions). Empty for a leaf.
        /// Not null, and without null items.
        /// </summary>
        public List<SelectionNode> Children
        {
            get { return _Children; }
            set { _Children = CliGuard.NoNulls(value); }
        }
    }
}
