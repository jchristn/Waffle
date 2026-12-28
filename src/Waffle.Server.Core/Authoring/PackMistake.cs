namespace Waffle.Server.Core.Authoring
{
    /// <summary>
    /// A mistake that is put into a file, to see whether the tests of the agent find it.
    /// </summary>
    public class PackMistake
    {
        private string? _Id = null;
        private string? _File = null;
        private string? _Find = null;
        private string? _Replace = null;

        /// <summary>
        /// Name of the mistake, unique in the task. At most 10,000 characters.
        /// </summary>
        public string? Id
        {
            get { return _Id; }
            set { _Id = TestLimits.Value(value); }
        }

        /// <summary>
        /// File in the workspace. At most 10,000 characters.
        /// </summary>
        public string? File
        {
            get { return _File; }
            set { _File = TestLimits.Value(value); }
        }

        /// <summary>
        /// Text that is replaced. At most 1,000,000 characters.
        /// </summary>
        public string? Find
        {
            get { return _Find; }
            set { _Find = TestLimits.Text(value); }
        }

        /// <summary>
        /// Text that takes its place. At most 1,000,000 characters.
        /// </summary>
        public string? Replace
        {
            get { return _Replace; }
            set { _Replace = TestLimits.Text(value); }
        }
    }
}
