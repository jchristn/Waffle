namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;

    /// <summary>
    /// Commands that must succeed before any work was done.
    /// </summary>
    public class PackCheckCommands
    {
        private List<PackCommandLine>? _Build = null;
        private List<PackCommandLine>? _Test = null;

        /// <summary>
        /// Commands that build the starting files. At most 1,000.
        /// </summary>
        public List<PackCommandLine>? Build
        {
            get { return _Build; }
            set { _Build = TestLimits.Items(value); }
        }

        /// <summary>
        /// Commands that test the starting files. At most 1,000.
        /// </summary>
        public List<PackCommandLine>? Test
        {
            get { return _Test; }
            set { _Test = TestLimits.Items(value); }
        }
    }
}
