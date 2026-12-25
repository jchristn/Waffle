namespace Waffle.Catalog
{
    /// <summary>
    /// A behavior Waffle measures.
    /// </summary>
    public class Dimension
    {
        private string _Id = "";
        private string _Name = "";
        private string _Description = "";

        /// <summary>
        /// Dimension id, for example instructions.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// Display name.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = value ?? ""; }
        }

        /// <summary>
        /// What the dimension measures, in one sentence.
        /// </summary>
        public string Description
        {
            get { return _Description; }
            set { _Description = value ?? ""; }
        }

        /// <summary>
        /// True when the dimension is scored by the Brier skill of stated confidence rather than by check pass rates.
        /// </summary>
        public bool CalibrationScored { get; set; } = false;
    }
}
