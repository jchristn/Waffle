namespace Test.Shared.Packs
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Workspaces;

    /// <summary>
    /// The optional parts of a workspace that a test knows to have them.
    /// </summary>
    public static class WorkspaceParts
    {
        /// <summary>
        /// Take a snapshot.
        /// </summary>
        /// <param name="workspace">Workspace with snapshots.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Snapshot.</returns>
        public static Task<WorkspaceSnapshot> SnapshotAsync(this IWorkspace workspace, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(workspace);
            return ((IWorkspaceSnapshots)workspace).SnapshotAsync(token);
        }

        /// <summary>
        /// Delete a file.
        /// </summary>
        /// <param name="workspace">Workspace with deletes.</param>
        /// <param name="relativePath">Path.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static Task DeleteAsync(this IWorkspace workspace, string relativePath, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(workspace);
            return ((IWorkspaceDeletes)workspace).DeleteAsync(relativePath, token);
        }
    }
}
