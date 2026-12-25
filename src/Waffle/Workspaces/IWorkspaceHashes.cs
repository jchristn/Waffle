namespace Waffle.Workspaces
{
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Optional part of a workspace: it can hash a file where the file is. A byteComparison grader uses it for a file whose
    /// bytes ReadAsync cannot return.
    /// </summary>
    public interface IWorkspaceHashes
    {
        /// <summary>
        /// How <see cref="HashAsync"/> hashes. Always the same for one workspace.
        /// </summary>
        WorkspaceHashEnum HashKind { get; }

        /// <summary>
        /// Hash the exact bytes of a file.
        /// </summary>
        /// <param name="relativePath">Path inside the workspace.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The hash in hexadecimal, in either case, or null when there is no such file.</returns>
        /// <exception cref="Waffle.Exceptions.WorkspacePathException">The path is not inside the workspace.</exception>
        /// <exception cref="Waffle.Exceptions.SandboxException">The file cannot be read.</exception>
        /// <exception cref="Waffle.Exceptions.WorkspaceUnavailableException">The computer cannot be reached.</exception>
        Task<string?> HashAsync(string relativePath, CancellationToken token);
    }
}
