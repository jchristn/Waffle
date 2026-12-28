namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;

    /// <summary>
    /// A command that a runner starts without a shell.
    /// </summary>
    public class PackCommandLine
    {
        private string? _Executable = null;
        private List<string>? _Arguments = null;
        private int? _ExpectedExitCode = null;
        private int? _TimeoutSeconds = null;

        /// <summary>
        /// Program name, or a path inside the workspace. At most 10,000 characters.
        /// </summary>
        public string? Executable
        {
            get { return _Executable; }
            set { _Executable = TestLimits.Value(value); }
        }

        /// <summary>
        /// Its arguments, one entry for each. At most 1,000.
        /// </summary>
        public List<string>? Arguments
        {
            get { return _Arguments; }
            set { _Arguments = TestLimits.Texts(value, TestLimits.MaxText); }
        }

        /// <summary>
        /// Exit code that counts as success, -255 to 255. Default 0.
        /// </summary>
        public int? ExpectedExitCode
        {
            get { return _ExpectedExitCode; }
            set { _ExpectedExitCode = Require.Range(value, -255, 255); }
        }

        /// <summary>
        /// Longest time in seconds, 1 to 7,200. Default 600.
        /// </summary>
        public int? TimeoutSeconds
        {
            get { return _TimeoutSeconds; }
            set { _TimeoutSeconds = Require.Range(value, 1, 7200); }
        }
    }
}
