namespace Waffle.Subjects
{
    /// <summary>
    /// Describes a subject for the report.
    /// </summary>
    public class SubjectInfo
    {
        private string _Model = "";
        private string _Tools = "off";

        /// <summary>
        /// Access kind.
        /// </summary>
        public AccessKindEnum Access { get; set; } = AccessKindEnum.Custom;

        /// <summary>
        /// API provider (openai, anthropic, gemini) or null.
        /// </summary>
        public string? Provider { get; set; }

        /// <summary>
        /// Base URL, or null.
        /// </summary>
        public string? Endpoint { get; set; }

        /// <summary>
        /// Requested model name.
        /// </summary>
        public string Model
        {
            get { return _Model; }
            set { _Model = value ?? ""; }
        }

        /// <summary>
        /// Model name reported by the endpoint, which can differ when a gateway routes elsewhere.
        /// </summary>
        public string? ServedModel { get; set; }

        /// <summary>
        /// Authentication mode and source.
        /// </summary>
        public AuthInfo? Auth { get; set; }

        /// <summary>
        /// Tool mode in effect: native, sandbox or off.
        /// </summary>
        public string Tools
        {
            get { return _Tools; }
            set { _Tools = value ?? "off"; }
        }

        /// <summary>
        /// Harness adapter name, for harness subjects.
        /// </summary>
        public string? Harness { get; set; }

        /// <summary>
        /// Harness version reported by the executable, when known.
        /// </summary>
        public string? HarnessVersion { get; set; }

        /// <summary>
        /// Command path, for command subjects.
        /// </summary>
        public string? Command { get; set; }
    }
}
