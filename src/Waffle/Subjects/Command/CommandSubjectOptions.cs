namespace Waffle.Subjects.Command
{
    using System.Collections.Generic;

    /// <summary>
    /// Settings for a command subject.
    /// </summary>
    public class CommandSubjectOptions
    {
        /// <summary>
        /// Executable path or name on PATH. Required.
        /// </summary>
        public string Command { get; set; } = "";

        /// <summary>
        /// Literal arguments, no shell parsing. {promptFile} and {prompt} are substituted.
        /// </summary>
        public List<string> Arguments { get; set; } = new List<string>();

        /// <summary>
        /// How the prompt is passed. Default Stdin.
        /// </summary>
        public CommandInputModeEnum InputMode { get; set; } = CommandInputModeEnum.Stdin;

        /// <summary>
        /// How the response is read. Default Text.
        /// </summary>
        public CommandOutputModeEnum OutputMode { get; set; } = CommandOutputModeEnum.Text;

        /// <summary>
        /// Dotted path into the JSON output, for example choices.0.message.content.
        /// </summary>
        public string? OutputPath { get; set; }

        /// <summary>
        /// Model name recorded in the report.
        /// </summary>
        public string Model { get; set; } = "";

        /// <summary>
        /// Per-call timeout in seconds, 1 to 3600. Default 300.
        /// </summary>
        public int TimeoutSeconds { get; set; } = 300;

        /// <summary>
        /// Extra environment variables for the process.
        /// </summary>
        public Dictionary<string, string> Environment { get; set; } = new Dictionary<string, string>();
    }
}
