namespace Waffle.Server.Core.Transfer
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// Input of an export job.
    /// </summary>
    public sealed class ExportInput
    {
        private List<string> _RunIds = new List<string>();
        private ExportFormatEnum _Format = ExportFormatEnum.Json;

        /// <summary>
        /// Runs. Default empty.
        /// </summary>
        public List<string> RunIds
        {
            get { return _RunIds; }
            set { _RunIds = value ?? new List<string>(); }
        }

        /// <summary>
        /// Format. Default <see cref="ExportFormatEnum.Json"/>.
        /// </summary>
        public ExportFormatEnum Format
        {
            get { return _Format; }
            set { _Format = Require.Defined(value, nameof(Format)); }
        }

        /// <summary>
        /// Whether to include conversations. Default true.
        /// </summary>
        public bool IncludeTranscripts { get; set; } = true;

        /// <summary>
        /// Whether to include the evidence of checks. Default true.
        /// </summary>
        public bool IncludeEvidence { get; set; } = true;
    }
}
