namespace Waffle.Cli.Tui.Catalog
{
    /// <summary>
    /// One row of the dimensions table.
    /// </summary>
    public class DimensionRow
    {
        /// <summary>
        /// Dimension id.
        /// </summary>
        public string Id { get; set; } = "";

        /// <summary>
        /// Description.
        /// </summary>
        public string Description { get; set; } = "";

        /// <summary>
        /// Number of sub-dimensions.
        /// </summary>
        public int SubDimensions { get; set; } = 0;

        /// <summary>
        /// Number of templates.
        /// </summary>
        public int Templates { get; set; } = 0;

        /// <summary>
        /// Access the templates need.
        /// </summary>
        public string Needs { get; set; } = "";

        /// <summary>
        /// True when grading uses a judge.
        /// </summary>
        public bool Judge { get; set; } = false;
    }
}
