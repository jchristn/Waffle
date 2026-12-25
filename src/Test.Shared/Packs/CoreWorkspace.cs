namespace Test.Shared.Packs
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Workspaces;

    /// <summary>
    /// A workspace on another computer that has only the required parts: it runs commands, and reads and writes files.
    /// </summary>
    public class CoreWorkspace : IWorkspace, IWorkspaceProvider
    {
        private IWorkspace? _Inner = null;

        /// <summary>
        /// The workspace that does the work.
        /// </summary>
        public IWorkspace Inner
        {
            get { return _Inner ?? throw new InvalidOperationException("Not created yet."); }
            set { _Inner = value ?? throw new ArgumentNullException(nameof(value)); }
        }

        /// <summary>
        /// End of the names of files whose bytes cannot be transferred, or null.
        /// </summary>
        public string? NotText { get; set; }

        /// <inheritdoc />
        public string Id
        {
            get { return "core"; }
        }

        /// <inheritdoc />
        public string HostLabel
        {
            get { return "elsewhere"; }
        }

        /// <inheritdoc />
        public string? LocalPath
        {
            get { return null; }
        }

        /// <inheritdoc />
        public Task<WorkspaceCommandResult> RunAsync(WorkspaceCommand command, CancellationToken token)
        {
            return Inner.RunAsync(command, token);
        }

        /// <inheritdoc />
        public Task<byte[]?> ReadAsync(string relativePath, CancellationToken token)
        {
            CheckText(relativePath);
            return Inner.ReadAsync(relativePath, token);
        }

        /// <inheritdoc />
        public Task WriteAsync(string relativePath, byte[] content, CancellationToken token)
        {
            return Inner.WriteAsync(relativePath, content, token);
        }

        /// <inheritdoc />
        public async Task<IWorkspace> CreateAsync(string label, CancellationToken token)
        {
            CoreWorkspace ret = (CoreWorkspace)MemberwiseClone();
            ret.Inner = await new LocalWorkspaceProvider().CreateAsync(label, token).ConfigureAwait(false);
            return ret;
        }

        /// <inheritdoc />
        public ValueTask DisposeAsync()
        {
            GC.SuppressFinalize(this);
            return Inner.DisposeAsync();
        }

        private void CheckText(string path)
        {
            if (NotText != null && path != null && path.EndsWith(NotText, StringComparison.Ordinal)) throw new WorkspaceUnsupportedException(path + " is not text, and elsewhere transfers only text");
        }
    }
}
