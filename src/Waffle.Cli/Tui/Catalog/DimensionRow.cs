namespace Waffle.Cli.Tui.Catalog
{
    /// <summary>
    /// One row of the dimensions table.
    /// </summary>
    public class DimensionRow
    {
        private string _Id = "";
        private string _Description = "";
        private int _SubDimensions = 0;
        private int _Templates = 0;
        private string _Needs = "";

        /// <summary>
        /// Dimension id.
        /// Not null.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Description.
        /// Not null.
        /// </summary>
        public string Description
        {
            get { return _Description; }
            set { _Description = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Number of sub-dimensions.
        /// Values below 0 count as 0.
        /// </summary>
        public int SubDimensions
        {
            get { return _SubDimensions; }
            set { _SubDimensions = CliGuard.AtLeast(value, 0); }
        }

        /// <summary>
        /// Number of templates.
        /// Values below 0 count as 0.
        /// </summary>
        public int Templates
        {
            get { return _Templates; }
            set { _Templates = CliGuard.AtLeast(value, 0); }
        }

        /// <summary>
        /// Access the templates need.
        /// Not null.
        /// </summary>
        public string Needs
        {
            get { return _Needs; }
            set { _Needs = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// True when grading uses a judge.
        /// </summary>
        public bool Judge { get; set; } = false;
    }
}
