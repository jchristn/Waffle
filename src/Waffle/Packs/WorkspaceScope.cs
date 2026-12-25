namespace Waffle.Packs
{
    using System;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Workspaces;

    /// <summary>
    /// Disposes a workspace. One that cannot be removed is reported, because the result of the work in it is already known.
    /// </summary>
    internal sealed class WorkspaceScope : IAsyncDisposable
    {
        private readonly IWorkspace _Workspace;
        private readonly Action<string>? _Problem;

        internal WorkspaceScope(IWorkspace workspace, Action<string>? problem)
        {
            _Workspace = Guard.NotNull(workspace, nameof(workspace));
            _Problem = problem;
        }

        /// <inheritdoc />
        public async ValueTask DisposeAsync()
        {
            try
            {
                await _Workspace.DisposeAsync().ConfigureAwait(false);
            }
            catch (SandboxException ex)
            {
                _Problem?.Invoke("the workspace " + _Workspace.Id + " could not be removed: " + ex.Message);
            }
        }
    }
}
