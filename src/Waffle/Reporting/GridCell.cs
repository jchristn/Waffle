namespace Waffle.Reporting
{
    /// <summary>
    /// One cell of a two-parameter grid.
    /// </summary>
    public class GridCell
    {
        /// <summary>
        /// Row parameter value.
        /// </summary>
        public string Row { get; set; } = "";

        /// <summary>
        /// Column parameter value.
        /// </summary>
        public string Column { get; set; } = "";

        /// <summary>
        /// Mean trial score, or null when not applicable.
        /// </summary>
        public double? Compliance { get; set; }

        /// <summary>
        /// Graded trials.
        /// </summary>
        public int Trials { get; set; } = 0;
    }
}
