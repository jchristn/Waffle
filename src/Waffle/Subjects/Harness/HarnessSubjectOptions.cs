namespace Waffle.Subjects.Harness
{
    using System.Collections.Generic;

    /// <summary>
    /// Settings for a harness subject.
    /// </summary>
    public class HarnessSubjectOptions
    {
        /// <summary>
        /// Adapter name: claude-code, codex, gemini, cursor, opencode, pi or mux. Required.
        /// </summary>
        public string Harness { get; set; } = "";

        /// <summary>
        /// Harness executable; null finds the adapter default on PATH.
        /// </summary>
        public string? ExecutablePath { get; set; }

        /// <summary>
        /// Model passed to the harness.
        /// </summary>
        public string Model { get; set; } = "";

        /// <summary>
        /// Extra literal arguments.
        /// </summary>
        public List<string> ExtraArguments { get; set; } = new List<string>();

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
        public Dictionary<string, string> Environment { get; set; } = new Dictionary<string, string>();

        /// <summary>
        /// Per-episode timeout in seconds, 10 to 86400. Default 900.
        /// </summary>
        public int EpisodeTimeoutSeconds { get; set; } = 900;
    }
}
