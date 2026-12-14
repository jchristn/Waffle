namespace Waffle.Reporting
{
    using System.Collections.Generic;
    using Waffle.Subjects;

    /// <summary>
    /// The subject as recorded in a report.
    /// </summary>
    public class ReportSubject
    {
        /// <summary>
        /// api, harness, command or custom.
        /// </summary>
        public string Access { get; set; } = "api";

        /// <summary>
        /// API provider.
        /// </summary>
        public string? Provider { get; set; }

        /// <summary>
        /// Base URL (host replaced by *** when redacted).
        /// </summary>
        public string? Endpoint { get; set; }

        /// <summary>
        /// Requested model.
        /// </summary>
        public string Model { get; set; } = "";

        /// <summary>
        /// Model reported by the endpoint.
        /// </summary>
        public string? ServedModel { get; set; }

        /// <summary>
        /// Authentication mode and source, never the secret.
        /// </summary>
        public AuthInfo? Auth { get; set; }

        /// <summary>
        /// Tool mode in effect.
        /// </summary>
        public string Tools { get; set; } = "off";

        /// <summary>
        /// Harness adapter.
        /// </summary>
        public string? Harness { get; set; }

        /// <summary>
        /// Harness version.
        /// </summary>
        public string? HarnessVersion { get; set; }

        /// <summary>
        /// Command path for command subjects.
        /// </summary>
        public string? Command { get; set; }

        /// <summary>
        /// Sampling settings.
        /// </summary>
        public SamplingSettings Sampling { get; set; } = new SamplingSettings();

        /// <summary>
        /// Notes about the subject, for example that a harness result measures the model and the harness together.
        /// </summary>
        public List<string> Notes { get; set; } = new List<string>();
    }
}
