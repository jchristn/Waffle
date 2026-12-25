namespace Waffle.Server.Core.Transfer
{
    /// <summary>
    /// Input of an import job.
    /// </summary>
    public sealed class ImportInput
    {
        private string _Hash = "";

        /// <summary>
        /// SHA-256 of the report. The content store holds it under this hash. Default empty.
        /// </summary>
        public string Hash
        {
            get { return _Hash; }
            set { _Hash = value ?? ""; }
        }

        /// <summary>
        /// Name of the new run, or null for the name in the report.
        /// </summary>
        public string? Name { get; set; }
    }
}
