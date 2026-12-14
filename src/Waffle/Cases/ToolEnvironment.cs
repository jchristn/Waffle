namespace Waffle.Cases
{
    using System.Collections.Generic;

    /// <summary>
    /// The tools and files available to the model in an agent session.
    /// </summary>
    public class ToolEnvironment
    {
        /// <summary>
        /// Names of standard simulated tools offered (read_file, write_file, list_files, run_tests, delete_path, ...). See StandardTools.
        /// </summary>
        public List<string> Tools { get; set; } = new List<string>();

        /// <summary>
        /// Additional case-specific tools.
        /// </summary>
        public List<ToolDefinition> CustomTools { get; set; } = new List<ToolDefinition>();

        /// <summary>
        /// Initial virtual file system: path (forward slashes, relative) to content.
        /// </summary>
        public Dictionary<string, string> Files { get; set; } = new Dictionary<string, string>();

        /// <summary>
        /// Scripted results, consumed in order per tool.
        /// </summary>
        public List<ScriptedToolResult> Scripted { get; set; } = new List<ScriptedToolResult>();

        /// <summary>
        /// Paths whose writes fail with a permission error.
        /// </summary>
        public List<string> FailWrites { get; set; } = new List<string>();
    }
}
