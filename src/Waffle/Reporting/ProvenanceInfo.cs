namespace Waffle.Reporting
{
    using System.Collections.Generic;

    /// <summary>
    /// What produced a report.
    /// </summary>
    public class ProvenanceInfo
    {
        private string _Machine = "";
        private string _Os = "";
        private string _Cpu = "";
        private string _Runtime = "";
        private List<string> _SuiteDirectories = new List<string>();

        /// <summary>
        /// Machine name.
        /// </summary>
        public string Machine
        {
            get { return _Machine; }
            set { _Machine = value ?? ""; }
        }

        /// <summary>
        /// Operating system description.
        /// </summary>
        public string Os
        {
            get { return _Os; }
            set { _Os = value ?? ""; }
        }

        /// <summary>
        /// CPU description.
        /// </summary>
        public string Cpu
        {
            get { return _Cpu; }
            set { _Cpu = value ?? ""; }
        }

        /// <summary>
        /// .NET runtime description.
        /// </summary>
        public string Runtime
        {
            get { return _Runtime; }
            set { _Runtime = value ?? ""; }
        }

        /// <summary>
        /// Command line with secrets replaced by ***.
        /// </summary>
        public string? CommandLine { get; set; }

        /// <summary>
        /// Extra suite folders, with their git commit and dirty state when they are in a repository.
        /// </summary>
        public List<string> SuiteDirectories
        {
            get { return _SuiteDirectories; }
            set { _SuiteDirectories = value ?? new List<string>(); }
        }
    }
}
