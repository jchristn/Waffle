namespace Waffle.Cli.Tui.Screens
{
    using System.Collections.Generic;

    /// <summary>
    /// A node of the dimension selection tree: a dimension with its sub-dimensions.
    /// </summary>
    public class SelectionNode
    {
        /// <summary>
        /// Dimension or sub-dimension id.
        /// </summary>
        public string Id { get; set; } = "";

        /// <summary>
        /// Text shown in the tree.
        /// </summary>
        public string Label { get; set; } = "";

        /// <summary>
        /// Child nodes (sub-dimensions). Empty for a leaf.
        /// </summary>
        public List<SelectionNode> Children { get; set; } = new List<SelectionNode>();
    }
}
