namespace Waffle.Workspaces
{
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Optional part of a workspace: it can delete files. Without it, files that a grader adds, such as hidden tests, stay in
    /// the workspace and are listed in the result's RestoreProblems; the outcome is the same.
    /// </summary>
    public interface IWorkspaceDeletes
    {
        /// <summary>
        /// Delete a file or a link. A link's target is left alone, and a missing file is not an error.
        /// </summary>
        /// <param name="relativePath">Path inside the workspace.</param>
        /// <param name="token">Cancellation token.</param>
        /// <exception cref="Waffle.Exceptions.WorkspacePathException">The path is not inside the workspace.</exception>
        /// <exception cref="Waffle.Exceptions.SandboxException">The file cannot be deleted, or the path is a folder.</exception>
        /// <exception cref="Waffle.Exceptions.WorkspaceUnavailableException">The computer cannot be reached.</exception>
        Task DeleteAsync(string relativePath, CancellationToken token);
    }
}
