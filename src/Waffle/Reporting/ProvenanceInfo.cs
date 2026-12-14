namespace Waffle.Reporting
{
    using System.Collections.Generic;

    /// <summary>
    /// What produced a report.
    /// </summary>
    public class ProvenanceInfo
    {
        /// <summary>
        /// Machine name.
        /// </summary>
        public string Machine { get; set; } = "";

        /// <summary>
        /// Operating system description.
        /// </summary>
        public string Os { get; set; } = "";

        /// <summary>
        /// CPU description.
        /// </summary>
        public string Cpu { get; set; } = "";

        /// <summary>
        /// .NET runtime description.
        /// </summary>
        public string Runtime { get; set; } = "";

        /// <summary>
        /// Command line with secrets replaced by ***.
        /// </summary>
        public string? CommandLine { get; set; }

        /// <summary>
        /// Extra suite folders, with their git commit and dirty state when they are in a repository.
        /// </summary>
        public List<string> SuiteDirectories { get; set; } = new List<string>();
    }
}
