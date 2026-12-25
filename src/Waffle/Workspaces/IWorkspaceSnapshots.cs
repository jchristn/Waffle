namespace Waffle.Workspaces
{
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Optional part of a workspace: it can list its files. Without it, a pack run does not say which files the subject
    /// changed, and warns once; the outcomes are the same.
    /// </summary>
    public interface IWorkspaceSnapshots
    {
        /// <summary>
        /// Record every file. Version control data, Waffle's own folder and tool caches are left out.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The snapshot.</returns>
        /// <exception cref="Waffle.Exceptions.SandboxException">The workspace cannot be read.</exception>
        /// <exception cref="Waffle.Exceptions.WorkspaceUnavailableException">The computer cannot be reached.</exception>
        Task<WorkspaceSnapshot> SnapshotAsync(CancellationToken token);
    }
}
