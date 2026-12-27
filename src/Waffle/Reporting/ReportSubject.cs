namespace Waffle.Reporting
{
    using System.Collections.Generic;
    using Waffle.Subjects;

    /// <summary>
    /// The subject as recorded in a report.
    /// </summary>
    public class ReportSubject
    {
        private string _Access = "api";
        private string _Model = "";
        private string _Tools = "off";
        private SamplingSettings _Sampling = new SamplingSettings();
        private List<string> _Notes = new List<string>();
        private int? _ContextTokens = null;

        /// <summary>
        /// api, harness, command or custom.
        /// </summary>
        public string Access
        {
            get { return _Access; }
            set { _Access = value ?? "api"; }
        }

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
        public string Model
        {
            get { return _Model; }
            set { _Model = value ?? ""; }
        }

        /// <summary>
        /// Model reported by the endpoint.
        /// </summary>
        public string? ServedModel { get; set; }

        /// <summary>
        /// How the weights of the model were made smaller, for example <c>Q4_K_M</c>, or null when the endpoint does not tell.
        /// </summary>
        public string? Quantization { get; set; }

        /// <summary>
        /// Number of parameters as the endpoint writes it, for example <c>30.5B</c>, or null when it does not tell.
        /// </summary>
        public string? ParameterSize { get; set; }

        /// <summary>
        /// Context window that the endpoint gives the model, in tokens, or null when it does not tell. Minimum 0.
        /// </summary>
        public int? ContextTokens
        {
            get { return _ContextTokens; }
            set { _ContextTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Authentication mode and source, never the secret.
        /// </summary>
        public AuthInfo? Auth { get; set; }

        /// <summary>
        /// Tool mode in effect.
        /// </summary>
        public string Tools
        {
            get { return _Tools; }
            set { _Tools = value ?? "off"; }
        }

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
        public SamplingSettings Sampling
        {
            get { return _Sampling; }
            set { _Sampling = value ?? new SamplingSettings(); }
        }

        /// <summary>
        /// Notes about the subject, for example that a harness result measures the model and the harness together.
        /// </summary>
        public List<string> Notes
        {
            get { return _Notes; }
            set { _Notes = value ?? new List<string>(); }
        }
    }
}
