namespace Waffle.Server.Core.Authoring
{
    /// <summary>
    /// A file of the workspace and what it must be.
    /// </summary>
    public class PackFilePair
    {
        private string? _Path = null;
        private string? _Expected = null;

        /// <summary>
        /// File in the workspace. At most 10,000 characters.
        /// </summary>
        public string? Path
        {
            get { return _Path; }
            set { _Path = TestLimits.Value(value); }
        }

        /// <summary>
        /// File in the pack with the right content. At most 10,000 characters.
        /// </summary>
        public string? Expected
        {
            get { return _Expected; }
            set { _Expected = TestLimits.Value(value); }
        }
    }
}
