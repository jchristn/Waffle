namespace Waffle.Runner.Execution
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Runner.Protocol;
    using Waffle.Workspaces;

    /// <summary>
    /// Passes everything on to another workspace and ends the trial when it is closed.
    /// </summary>
    internal sealed class RunnerWorkspace : IWorkspace, IWorkspaceDeletes, IWorkspaceSnapshots
    {
        private readonly IWorkspace _Inner;
        private readonly IDisposable _Trial;

        public string Id
        {
            get { return _Inner.Id; }
        }

        public string HostLabel
        {
            get { return _Inner.HostLabel; }
        }

        public string? LocalPath
        {
            get { return _Inner.LocalPath; }
        }

        internal RunnerWorkspace(IWorkspace inner, IDisposable trial)
        {
            _Inner = RunnerGuard.NotNull(inner, nameof(inner));
            _Trial = RunnerGuard.NotNull(trial, nameof(trial));
        }

        public Task<WorkspaceCommandResult> RunAsync(WorkspaceCommand command, CancellationToken token)
        {
            return _Inner.RunAsync(command, token);
        }

        public Task<byte[]?> ReadAsync(string relativePath, CancellationToken token)
        {
            return _Inner.ReadAsync(relativePath, token);
        }

        public Task WriteAsync(string relativePath, byte[] content, CancellationToken token)
        {
            return _Inner.WriteAsync(relativePath, content, token);
        }

        public Task DeleteAsync(string relativePath, CancellationToken token)
        {
            IWorkspaceDeletes deletes = _Inner as IWorkspaceDeletes ?? throw new WorkspaceUnsupportedException("This workspace cannot delete '" + relativePath + "'.");
            return deletes.DeleteAsync(relativePath, token);
        }

        public Task<WorkspaceSnapshot> SnapshotAsync(CancellationToken token)
        {
            IWorkspaceSnapshots snapshots = _Inner as IWorkspaceSnapshots ?? throw new WorkspaceUnsupportedException("This workspace cannot take snapshots.");
            return snapshots.SnapshotAsync(token);
        }

        public async ValueTask DisposeAsync()
        {
            try
            {
                await _Inner.DisposeAsync().ConfigureAwait(false);
            }
            finally
            {
                _Trial.Dispose();
            }
        }
    }
}
