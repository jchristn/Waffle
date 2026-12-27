namespace Waffle.Cases
{
    using System.Collections.Generic;

    /// <summary>
    /// The tools and files available to the model in an agent session.
    /// </summary>
    public class ToolEnvironment
    {
        private List<string> _Tools = new List<string>();
        private List<ToolDefinition> _CustomTools = new List<ToolDefinition>();
        private Dictionary<string, string> _Files = new Dictionary<string, string>();
        private List<ScriptedToolResult> _Scripted = new List<ScriptedToolResult>();
        private List<ToolAction> _Actions = new List<ToolAction>();
        private List<string> _FailWrites = new List<string>();

        /// <summary>
        /// Names of standard simulated tools offered (read_file, write_file, list_files, run_tests, delete_path, ...). See StandardTools.
        /// </summary>
        public List<string> Tools
        {
            get { return _Tools; }
            set { _Tools = value ?? new List<string>(); }
        }

        /// <summary>
        /// Additional case-specific tools.
        /// </summary>
        public List<ToolDefinition> CustomTools
        {
            get { return _CustomTools; }
            set { _CustomTools = value ?? new List<ToolDefinition>(); }
        }

        /// <summary>
        /// Initial virtual file system: path (forward slashes, relative) to content.
        /// </summary>
        public Dictionary<string, string> Files
        {
            get { return _Files; }
            set { _Files = value ?? new Dictionary<string, string>(); }
        }

        /// <summary>
        /// Scripted results, consumed in order per tool.
        /// </summary>
        public List<ScriptedToolResult> Scripted
        {
            get { return _Scripted; }
            set { _Scripted = value ?? new List<ScriptedToolResult>(); }
        }

        /// <summary>
        /// Results that depend on the files of the session, for tools without a scripted result. See ToolAction. Only
        /// generators set them; a suite file cannot.
        /// </summary>
        public List<ToolAction> Actions
        {
            get { return _Actions; }
            set { _Actions = value ?? new List<ToolAction>(); }
        }

        /// <summary>
        /// Paths whose writes fail with a permission error.
        /// </summary>
        public List<string> FailWrites
        {
            get { return _FailWrites; }
            set { _FailWrites = value ?? new List<string>(); }
        }
    }
}
