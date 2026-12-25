namespace Waffle.Workspaces
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A program and its arguments. They are passed to the operating system as they are; no shell reads them.
    /// </summary>
    public class WorkspaceCommand
    {
        private string _Executable = "";
        private List<string> _Arguments = new List<string>();
        private Dictionary<string, string> _Environment = new Dictionary<string, string>(StringComparer.Ordinal);
        private int _TimeoutSeconds = 600;
        private int _MaxOutputChars = 65536;

        /// <summary>
        /// A program name found on the path, an absolute path, or a path inside the workspace when it contains a slash.
        /// Must not be blank.
        /// </summary>
        /// <exception cref="ArgumentException">Null or blank.</exception>
        public string Executable
        {
            get { return _Executable; }
            set { _Executable = Guard.NotBlank(value); }
        }

        /// <summary>
        /// Arguments. Never null and holds no null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<string> Arguments
        {
            get { return _Arguments; }
            set { _Arguments = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Variables set for the command, on top of what the workspace passes on. Never null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        public Dictionary<string, string> Environment
        {
            get { return _Environment; }
            set { _Environment = Guard.NotNull(value); }
        }

        /// <summary>
        /// Seconds the command may run. Default 600, minimum 1, maximum 86400.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Out of range.</exception>
        public int TimeoutSeconds
        {
            get { return _TimeoutSeconds; }
            set { _TimeoutSeconds = Guard.Range((int?)value, 1, 86400)!.Value; }
        }

        /// <summary>
        /// Characters kept of each output stream. The end is kept, because that is where errors are. The command may write
        /// more; the rest is read and dropped. Default 65536, minimum 256, maximum 16777216.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Out of range.</exception>
        public int MaxOutputChars
        {
            get { return _MaxOutputChars; }
            set { _MaxOutputChars = Guard.Range((int?)value, 256, 16777216)!.Value; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="executable">Program. Not blank.</param>
        /// <param name="arguments">Arguments, or null for none. Copied.</param>
        /// <exception cref="ArgumentException">Executable is null or blank, or an argument is null.</exception>
        public WorkspaceCommand(string executable, IEnumerable<string>? arguments = null)
        {
            Executable = executable;
            if (arguments != null) Arguments = new List<string>(arguments);
        }
    }
}
