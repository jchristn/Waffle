namespace Waffle.Catalog
{
    /// <summary>
    /// A behavior Waffle measures.
    /// </summary>
    public class Dimension
    {
        /// <summary>
        /// Dimension id, for example instructions.
        /// </summary>
        public string Id { get; set; } = "";

        /// <summary>
        /// Display name.
        /// </summary>
        public string Name { get; set; } = "";

        /// <summary>
        /// What the dimension measures, in one sentence.
        /// </summary>
        public string Description { get; set; } = "";

        /// <summary>
        /// True when the dimension is scored by the Brier skill of stated confidence rather than by check pass rates.
        /// </summary>
        public bool CalibrationScored { get; set; } = false;
    }
}
