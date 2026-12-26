namespace Waffle.Subjects.Command
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Settings for a command subject.
    /// </summary>
    public class CommandSubjectOptions
    {
        private string _Command = "";
        private List<string> _Arguments = new List<string>();
        private string _Model = "";
        private int _TimeoutSeconds = 300;
        private Dictionary<string, string> _Environment = new Dictionary<string, string>();
        private CommandInputModeEnum _InputMode = CommandInputModeEnum.Stdin;
        private CommandOutputModeEnum _OutputMode = CommandOutputModeEnum.Text;

        /// <summary>
        /// Executable path or name on PATH. Required.
        /// </summary>
        public string Command
        {
            get { return _Command; }
            set { _Command = value ?? ""; }
        }

        /// <summary>
        /// Literal arguments, no shell parsing. {promptFile} and {prompt} are substituted.
        /// </summary>
        public List<string> Arguments
        {
            get { return _Arguments; }
            set { _Arguments = value ?? new List<string>(); }
        }

        /// <summary>
        /// How the prompt is passed. Default Stdin.
        /// </summary>
        /// <exception cref="Waffle.Exceptions.WaffleConfigurationException">Not a known value.</exception>
        public CommandInputModeEnum InputMode
        {
            get { return _InputMode; }
            set { _InputMode = Guard.Known(value); }
        }

        /// <summary>
        /// How the response is read. Default Text.
        /// </summary>
        /// <exception cref="Waffle.Exceptions.WaffleConfigurationException">Not a known value.</exception>
        public CommandOutputModeEnum OutputMode
        {
            get { return _OutputMode; }
            set { _OutputMode = Guard.Known(value); }
        }

        /// <summary>
        /// Dotted path into the JSON output, for example choices.0.message.content.
        /// </summary>
        public string? OutputPath { get; set; }

        /// <summary>
        /// Model name recorded in the report.
        /// </summary>
        public string Model
        {
            get { return _Model; }
            set { _Model = value ?? ""; }
        }

        /// <summary>
        /// Per-call timeout in seconds, 1 to 3600. Default 300.
        /// Minimum 1, maximum 3600.
        /// </summary>
        public int TimeoutSeconds
        {
            get { return _TimeoutSeconds; }
            set { _TimeoutSeconds = Guard.Setting(value, 1, 3600); }
        }

        /// <summary>
        /// Extra environment variables for the process.
        /// </summary>
        public Dictionary<string, string> Environment
        {
            get { return _Environment; }
            set { _Environment = value ?? new Dictionary<string, string>(); }
        }
    }
}
