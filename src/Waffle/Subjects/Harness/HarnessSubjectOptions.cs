namespace Waffle.Subjects.Harness
{
    using System.Collections.Generic;

    /// <summary>
    /// Settings for a harness subject.
    /// </summary>
    public class HarnessSubjectOptions
    {
        private string _Harness = "";
        private string _Model = "";
        private List<string> _ExtraArguments = new List<string>();
        private Dictionary<string, string> _Environment = new Dictionary<string, string>();
        private int _EpisodeTimeoutSeconds = 900;

        /// <summary>
        /// Adapter name: claude-code, codex, gemini, cursor, opencode, pi or mux. Required.
        /// </summary>
        public string Harness
        {
            get { return _Harness; }
            set { _Harness = value ?? ""; }
        }

        /// <summary>
        /// Harness executable; null finds the adapter default on PATH.
        /// </summary>
        public string? ExecutablePath { get; set; }

        /// <summary>
        /// Model passed to the harness.
        /// </summary>
        public string Model
        {
            get { return _Model; }
            set { _Model = value ?? ""; }
        }

        /// <summary>
        /// Extra literal arguments.
        /// </summary>
        public List<string> ExtraArguments
        {
            get { return _ExtraArguments; }
            set { _ExtraArguments = value ?? new List<string>(); }
        }

        /// <summary>
        /// Harness config folder, for running as a specific account.
        /// </summary>
        public string? ConfigDirectory { get; set; }

        /// <summary>
        /// When true (default) the harness inherits Waffle's whole environment. When false it gets only a minimal set
        /// (PATH, HOME, USER, temp folders, locale, terminal and the Windows system variables) plus Environment, so
        /// provider keys and other secrets in Waffle's environment do not reach the harness.
        /// </summary>
        public bool InheritEnvironment { get; set; } = true;

        /// <summary>
        /// Environment variables for the harness (name to value). Values are treated as secrets.
        /// </summary>
        public Dictionary<string, string> Environment
        {
            get { return _Environment; }
            set { _Environment = value ?? new Dictionary<string, string>(); }
        }

        /// <summary>
        /// Per-episode timeout in seconds, 10 to 86400. Default 900.
        /// Minimum 10, maximum 86400.
        /// </summary>
        public int EpisodeTimeoutSeconds
        {
            get { return _EpisodeTimeoutSeconds; }
            set { _EpisodeTimeoutSeconds = Guard.Setting(value, 10, 86400); }
        }
    }
}
