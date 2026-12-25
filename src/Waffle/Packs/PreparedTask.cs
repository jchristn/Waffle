namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A task whose files are in the workspace.
    /// </summary>
    public class PreparedTask
    {
        private string _Pack = "";
        private string _Task = "";
        private string _ContentHash = "";
        private string _Prompt = "";
        private Dictionary<string, string> _Labels = new Dictionary<string, string>(StringComparer.Ordinal);
        private int? _TimeoutSeconds = null;
        private List<string> _MissingTools = new List<string>();

        /// <summary>
        /// Pack id. Never null.
        /// </summary>
        public string Pack
        {
            get { return _Pack; }
            set { _Pack = value ?? ""; }
        }

        /// <summary>
        /// Task id. Never null.
        /// </summary>
        public string Task
        {
            get { return _Task; }
            set { _Task = value ?? ""; }
        }

        /// <summary>
        /// Hash of the pack it came from. Never null.
        /// </summary>
        public string ContentHash
        {
            get { return _ContentHash; }
            set { _ContentHash = value ?? ""; }
        }

        /// <summary>
        /// System prompt, or null.
        /// </summary>
        public string? System { get; set; }

        /// <summary>
        /// Prompt with its attachments. Never null.
        /// </summary>
        public string Prompt
        {
            get { return _Prompt; }
            set { _Prompt = value ?? ""; }
        }

        /// <summary>
        /// Labels of the task. Never null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        public Dictionary<string, string> Labels
        {
            get { return _Labels; }
            set { _Labels = Guard.NotNull(value); }
        }

        /// <summary>
        /// Seconds the manifest gives the subject, or null. Minimum 1, maximum 86400.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Out of range.</exception>
        public int? TimeoutSeconds
        {
            get { return _TimeoutSeconds; }
            set { _TimeoutSeconds = Guard.Range((int?)value, 1, 86400); }
        }

        /// <summary>
        /// True when the tools were looked for. They are not when commands are not allowed.
        /// </summary>
        public bool ToolchainChecked { get; set; }

        /// <summary>
        /// Tools that were not found. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<string> MissingTools
        {
            get { return _MissingTools; }
            set { _MissingTools = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Why the task could not run here, or null when it can.
        /// </summary>
        public string? Problem { get; set; }
    }
}
