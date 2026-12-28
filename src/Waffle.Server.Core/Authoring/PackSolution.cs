namespace Waffle.Server.Core.Authoring
{
    /// <summary>
    /// A solution of a task that passes its check.
    /// </summary>
    public class PackSolution
    {
        private string? _Overlay = null;
        private string? _Output = null;

        /// <summary>
        /// Folder in the pack with the changed files. At most 10,000 characters.
        /// </summary>
        public string? Overlay
        {
            get { return _Overlay; }
            set { _Overlay = TestLimits.Value(value); }
        }

        /// <summary>
        /// Text file of the pack with the final answer. At most 10,000 characters.
        /// </summary>
        public string? Output
        {
            get { return _Output; }
            set { _Output = TestLimits.Value(value); }
        }
    }
}
