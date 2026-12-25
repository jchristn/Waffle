namespace Waffle.Runner.Policy
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// A command that the server may use by name. The server never sees or chooses the command line.
    /// </summary>
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    public class RunnerCommandRule
    {
        private string _Name = "";
        private string _Executable = "";
        private List<string> _Arguments = new List<string>();
        private string _Input = "stdin";
        private string _Output = "text";
        private string? _OutputPath = null;

        /// <summary>
        /// Name offered to the server.
        /// 1 to 64 characters.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = RunnerGuard.Name(value, 64); }
        }

        /// <summary>
        /// Executable.
        /// Not empty.
        /// </summary>
        public string Executable
        {
            get { return _Executable; }
            set { _Executable = RunnerGuard.Text(value, 4096); }
        }

        /// <summary>
        /// Literal arguments. {prompt} and {promptFile} are replaced.
        /// At most 256.
        /// </summary>
        public List<string> Arguments
        {
            get { return _Arguments; }
            set { _Arguments = RunnerGuard.Items(value, 256); }
        }

        /// <summary>
        /// How the prompt reaches the command: stdin, file or arg.
        /// Default stdin.
        /// </summary>
        public string Input
        {
            get { return _Input; }
            set { _Input = RunnerGuard.OneOf(value, "stdin", "file", "arg"); }
        }

        /// <summary>
        /// How the reply is read: text or json.
        /// Default text.
        /// </summary>
        public string Output
        {
            get { return _Output; }
            set { _Output = RunnerGuard.OneOf(value, "text", "json"); }
        }

        /// <summary>
        /// Dotted path into JSON output, or null.
        /// </summary>
        public string? OutputPath
        {
            get { return _OutputPath; }
            set { _OutputPath = RunnerGuard.OptionalText(value, 1024); }
        }
    }
}
