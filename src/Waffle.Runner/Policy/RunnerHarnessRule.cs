namespace Waffle.Runner.Policy
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// A harness that the server may use, and how it runs on this computer. The server chooses only the name, the model
    /// and the time limit.
    /// </summary>
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    public class RunnerHarnessRule
    {
        private string _Name = "";
        private string? _ExecutablePath = null;
        private List<string> _Arguments = new List<string>();
        private string? _ConfigDirectory = null;
        private List<string> _Environment = new List<string>();

        /// <summary>
        /// Harness name, for example claude-code.
        /// 1 to 64 characters.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = RunnerGuard.Name(value, 64); }
        }

        /// <summary>
        /// Executable, or null to find it on the PATH.
        /// </summary>
        public string? ExecutablePath
        {
            get { return _ExecutablePath; }
            set { _ExecutablePath = RunnerGuard.OptionalText(value, 4096); }
        }

        /// <summary>
        /// Extra arguments.
        /// At most 256.
        /// </summary>
        public List<string> Arguments
        {
            get { return _Arguments; }
            set { _Arguments = RunnerGuard.Items(value, 256); }
        }

        /// <summary>
        /// Configuration folder (account), or null for the default.
        /// </summary>
        public string? ConfigDirectory
        {
            get { return _ConfigDirectory; }
            set { _ConfigDirectory = RunnerGuard.OptionalText(value, 4096); }
        }

        /// <summary>
        /// Variables for the harness, each NAME=ENV_VAR.
        /// At most 256.
        /// </summary>
        public List<string> Environment
        {
            get { return _Environment; }
            set { _Environment = RunnerGuard.Items(value, 256); }
        }

        /// <summary>
        /// Whether the harness gets a minimal environment instead of the runner's.
        /// Default false.
        /// </summary>
        public bool CleanEnvironment { get; set; } = false;
    }
}
