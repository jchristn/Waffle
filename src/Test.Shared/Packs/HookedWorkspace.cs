namespace Test.Shared.Packs
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Workspaces;

    /// <summary>
    /// Passes everything to another workspace, after calling a hook that may throw or cancel.
    /// </summary>
    public sealed class HookedWorkspace : IWorkspace, IWorkspaceSnapshots, IWorkspaceDeletes
    {
        private readonly IWorkspace _Inner;

        /// <inheritdoc />
        public string Id
        {
            get { return _Inner.Id; }
        }

        /// <inheritdoc />
        public string HostLabel
        {
            get { return _Inner.HostLabel; }
        }

        /// <inheritdoc />
        public string? LocalPath
        {
            get { return _Inner.LocalPath; }
        }

        /// <summary>
        /// Called before a command.
        /// </summary>
        public Action<WorkspaceCommand>? BeforeRun { get; set; }

        /// <summary>
        /// Called before a write, with its path.
        /// </summary>
        public Action<string>? BeforeWrite { get; set; }

        /// <summary>
        /// Called after a write, with its path.
        /// </summary>
        public Action<string>? AfterWrite { get; set; }

        /// <summary>
        /// Called before every operation, with its name: run, read, write, delete, snapshot or dispose.
        /// </summary>
        public Action<string>? Before { get; set; }

        /// <summary>
        /// Wrap a workspace.
        /// </summary>
        /// <param name="inner">Workspace.</param>
        public HookedWorkspace(IWorkspace inner)
        {
            ArgumentNullException.ThrowIfNull(inner);
            _Inner = inner;
        }

        /// <inheritdoc />
        public Task<WorkspaceCommandResult> RunAsync(WorkspaceCommand command, CancellationToken token)
        {
            Before?.Invoke("run");
            BeforeRun?.Invoke(command);
            return _Inner.RunAsync(command, token);
        }

        /// <inheritdoc />
        public Task<byte[]?> ReadAsync(string relativePath, CancellationToken token)
        {
            Before?.Invoke("read");
            return _Inner.ReadAsync(relativePath, token);
        }

        /// <inheritdoc />
        public async Task WriteAsync(string relativePath, byte[] content, CancellationToken token)
        {
            Before?.Invoke("write");
            BeforeWrite?.Invoke(relativePath);
            await _Inner.WriteAsync(relativePath, content, token).ConfigureAwait(false);
            AfterWrite?.Invoke(relativePath);
        }

        /// <inheritdoc />
        public Task DeleteAsync(string relativePath, CancellationToken token)
        {
            Before?.Invoke("delete");
            return _Inner.DeleteAsync(relativePath, token);
        }

        /// <inheritdoc />
        public Task<WorkspaceSnapshot> SnapshotAsync(CancellationToken token)
        {
            Before?.Invoke("snapshot");
            return _Inner.SnapshotAsync(token);
        }

        /// <inheritdoc />
        public async ValueTask DisposeAsync()
        {
            await _Inner.DisposeAsync().ConfigureAwait(false);
            Before?.Invoke("dispose");
        }
    }
}
