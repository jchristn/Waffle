namespace Waffle.Subjects.Harness
{
    using System.Collections.Generic;

    /// <summary>
    /// What makes a harness use the MCP server with the tools of a case for one episode, and no other tools: files in the
    /// sandbox, environment variables and arguments. It never changes a file of the user.
    /// </summary>
    public class HarnessToolSetup
    {
        private Dictionary<string, string> _Files = new Dictionary<string, string>();
        private Dictionary<string, string> _Environment = new Dictionary<string, string>();
        private List<string> _Arguments = new List<string>();

        /// <summary>
        /// Files to write into the sandbox: relative path with forward slashes to content. Only the account that runs Waffle can
        /// read them. Null becomes empty.
        /// </summary>
        public Dictionary<string, string> Files
        {
            get { return _Files; }
            set { _Files = value ?? new Dictionary<string, string>(); }
        }

        /// <summary>
        /// Environment variables for the harness. Null becomes empty.
        /// </summary>
        public Dictionary<string, string> Environment
        {
            get { return _Environment; }
            set { _Environment = value ?? new Dictionary<string, string>(); }
        }

        /// <summary>
        /// Arguments, placed after those of BuildArguments and before the extra ones of the user. Everybody on the computer can
        /// read them while the harness runs, so they must not hold the token. Null becomes empty.
        /// </summary>
        public List<string> Arguments
        {
            get { return _Arguments; }
            set { _Arguments = value ?? new List<string>(); }
        }
    }
}
