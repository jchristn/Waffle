namespace Waffle.Exceptions
{
    /// <summary>
    /// Thrown when a path is absolute, leaves the workspace or passes through a link that does.
    /// </summary>
    public class WorkspacePathException : SandboxException
    {
        /// <summary>
        /// The path as it was given. Never null.
        /// </summary>
        public string RelativePath { get; } = "";

        /// <summary>
        /// Instantiate the exception.
        /// </summary>
        /// <param name="relativePath">The path as it was given, or null.</param>
        /// <param name="message">Message with context.</param>
        public WorkspacePathException(string? relativePath, string message) : base(message)
        {
            RelativePath = relativePath ?? "";
        }
    }
}
