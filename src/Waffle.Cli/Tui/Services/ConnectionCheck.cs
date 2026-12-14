namespace Waffle.Cli.Tui.Services
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;

    /// <summary>
    /// Result of one connection check: one tiny request to a subject, plus a tool-call probe for API subjects.
    /// </summary>
    public class ConnectionCheck
    {
        /// <summary>
        /// True when the subject answered.
        /// </summary>
        public bool Ok { get; set; } = false;

        /// <summary>
        /// Round trip of the first request, in milliseconds.
        /// </summary>
        public long LatencyMs { get; set; } = 0;

        /// <summary>
        /// Model the endpoint reported serving, or null.
        /// </summary>
        public string? ServedModel { get; set; } = null;

        /// <summary>
        /// What is known about tool support, for example "native (called get_time)".
        /// </summary>
        public string Tools { get; set; } = "";

        /// <summary>
        /// The reply, shortened.
        /// </summary>
        public string Reply { get; set; } = "";

        /// <summary>
        /// Why the check failed, or null.
        /// </summary>
        public string? Error { get; set; } = null;

        /// <summary>
        /// Warnings from building the subject.
        /// </summary>
        public List<string> Warnings { get; set; } = new List<string>();

        /// <summary>
        /// When the check finished.
        /// </summary>
        public DateTime CheckedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// One short status, for example "ok 120 ms" or "failed".
        /// </summary>
        /// <returns>Text.</returns>
        public string Short()
        {
            return Ok ? "ok " + LatencyMs.ToString(CultureInfo.InvariantCulture) + " ms" : "failed";
        }

        /// <summary>
        /// Lines for a status panel.
        /// </summary>
        /// <param name="model">Requested model.</param>
        /// <returns>Lines.</returns>
        public List<string> Lines(string model)
        {
            List<string> lines = new List<string>();
            if (Ok)
            {
                lines.Add("Connected in " + LatencyMs.ToString(CultureInfo.InvariantCulture) + " ms.");
                lines.Add("Model: " + model + ", served model: " + (ServedModel ?? "not reported"));
                lines.Add("Tool support: " + Tools);
                lines.Add("Reply: " + Reply);
            }
            else
            {
                lines.Add("Check failed: " + (Error ?? "unknown error"));
            }
            foreach (string w in Warnings) lines.Add("Warning: " + w);
            return lines;
        }
    }
}
