namespace Waffle.Reporting
{
    using System.Collections.Generic;

    /// <summary>
    /// A grid over two parameters (for example context length by needle depth).
    /// </summary>
    public class GridResult
    {
        private string _RowParameter = "";
        private string _ColumnParameter = "";
        private List<GridCell> _Cells = new List<GridCell>();

        /// <summary>
        /// Row parameter name.
        /// </summary>
        public string RowParameter
        {
            get { return _RowParameter; }
            set { _RowParameter = value ?? ""; }
        }

        /// <summary>
        /// Column parameter name.
        /// </summary>
        public string ColumnParameter
        {
            get { return _ColumnParameter; }
            set { _ColumnParameter = value ?? ""; }
        }

        /// <summary>
        /// Cells.
        /// </summary>
        public List<GridCell> Cells
        {
            get { return _Cells; }
            set { _Cells = value ?? new List<GridCell>(); }
        }
    }
}
