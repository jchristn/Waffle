namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Authoring;

    /// <summary>
    /// Copy of a task in the same pack.
    /// </summary>
    public class PackTaskCopyRequest
    {
        private string? _PackHash = null;
        private string? _Title = null;

        /// <summary>
        /// <c>packHash</c> of the pack as you read it. When it is given, a pack that changed since answers <c>conflict</c>.
        /// </summary>
        public string? PackHash
        {
            get { return _PackHash; }
            set { _PackHash = TestLimits.Name(value); }
        }

        /// <summary>
        /// Title of the copy, from which the server makes the id. Default: the title of the task.
        /// </summary>
        public string? Title
        {
            get { return _Title; }
            set { _Title = TestLimits.Value(value); }
        }
    }
}
