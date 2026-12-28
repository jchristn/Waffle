namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;

    /// <summary>
    /// A program that a pack needs, and the command that shows whether it is there.
    /// </summary>
    public class PackProgram
    {
        private string? _Name = null;
        private string? _Executable = null;
        private List<string>? _Arguments = null;
        private string? _Hint = null;

        /// <summary>
        /// Name by which tasks refer to it. At most 256 characters.
        /// </summary>
        public string? Name
        {
            get { return _Name; }
            set { _Name = TestLimits.Name(value); }
        }

        /// <summary>
        /// Program that is started. At most 10,000 characters.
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
        /// What to do when it is missing. At most 10,000 characters.
        /// </summary>
        public string? Hint
        {
            get { return _Hint; }
            set { _Hint = TestLimits.Value(value); }
        }
    }
}
