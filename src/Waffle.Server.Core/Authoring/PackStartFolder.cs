namespace Waffle.Server.Core.Authoring
{
    /// <summary>
    /// Folder with the files that every task starts with.
    /// </summary>
    public class PackStartFolder
    {
        private string? _Path = null;

        /// <summary>
        /// Folder in the pack. At most 10,000 characters.
        /// </summary>
        public string? Path
        {
            get { return _Path; }
            set { _Path = TestLimits.Value(value); }
        }
    }
}
