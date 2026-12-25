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
        private long _LatencyMs = 0;
        private string _Tools = "";
        private string _Reply = "";
        private List<string> _Warnings = new List<string>();

        /// <summary>
        /// True when the subject answered.
        /// </summary>
        public bool Ok { get; set; } = false;

        /// <summary>
        /// Round trip of the first request, in milliseconds.
        /// Values below 0 count as 0.
        /// </summary>
        public long LatencyMs
        {
            get { return _LatencyMs; }
            set { _LatencyMs = CliGuard.AtLeast(value, 0); }
        }

        /// <summary>
        /// Model the endpoint reported serving, or null.
        /// </summary>
        public string? ServedModel { get; set; } = null;

        /// <summary>
        /// What is known about tool support, for example "native (called get_time)".
        /// Not null.
        /// </summary>
        public string Tools
        {
            get { return _Tools; }
            set { _Tools = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// The reply, shortened.
        /// Not null.
        /// </summary>
        public string Reply
        {
            get { return _Reply; }
            set { _Reply = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Why the check failed, or null.
        /// </summary>
        public string? Error { get; set; } = null;

        /// <summary>
        /// Warnings from building the subject.
        /// Not null, and without null items.
        /// </summary>
        public List<string> Warnings
        {
            get { return _Warnings; }
            set { _Warnings = CliGuard.NoNulls(value); }
        }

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
            CliGuard.NotNull(model, nameof(model));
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
