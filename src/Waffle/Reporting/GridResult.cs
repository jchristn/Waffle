namespace Waffle.Reporting
{
    using System.Collections.Generic;

    /// <summary>
    /// A grid over two parameters (for example context length by needle depth).
    /// </summary>
    public class GridResult
    {
        /// <summary>
        /// Row parameter name.
        /// </summary>
        public string RowParameter { get; set; } = "";

        /// <summary>
        /// Column parameter name.
        /// </summary>
        public string ColumnParameter { get; set; } = "";

        /// <summary>
        /// Cells.
        /// </summary>
        public List<GridCell> Cells { get; set; } = new List<GridCell>();
    }
}
