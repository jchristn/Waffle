namespace Waffle.Server.Core.Requests
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// Runs to export.
    /// </summary>
    public class ExportRequest
    {
        private List<string>? _RunIds = null;
        private ExportFormatEnum? _Format = null;

        /// <summary>
        /// Runs, 1 to 100. Required.
        /// </summary>
        public List<string>? RunIds
        {
            get { return _RunIds; }
            set { _RunIds = Require.NoNullsIfGiven(value); }
        }

        /// <summary>
        /// Format. Default <c>json</c>. More than one run gives a zip file.
        /// </summary>
        public ExportFormatEnum? Format
        {
            get { return _Format; }
            set { _Format = Require.Defined(value); }
        }

        /// <summary>
        /// Whether to include conversations. Default true. Needs the right to read content.
        /// </summary>
        public bool? IncludeTranscripts { get; set; }
    }
}
