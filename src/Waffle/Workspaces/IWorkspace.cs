namespace Waffle.Workspaces
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// A folder that a trial works in, on this computer or elsewhere. Paths are relative to it and use forward slashes.
    /// Implementations must allow concurrent reads; callers do not write a file from two places at once. Every method throws
    /// WorkspaceUnavailableException when the computer that holds the workspace cannot be reached.
    /// </summary>
    public interface IWorkspace : IAsyncDisposable
    {
        /// <summary>
        /// Identifies the workspace. Never null.
        /// </summary>
        string Id { get; }

        /// <summary>
        /// Names the computer that holds the workspace, for messages. Never null.
        /// </summary>
        string HostLabel { get; }

        /// <summary>
        /// Absolute folder when the workspace is on this computer, otherwise null.
        /// </summary>
        string? LocalPath { get; }

        /// <summary>
        /// Run a command in the workspace, without a shell.
        /// </summary>
        /// <param name="command">Command. Not null.</param>
        /// <param name="token">Cancellation token. Canceling stops the whole process tree.</param>
        /// <returns>The result. A command that cannot be started or runs out of time is a result, not an exception.</returns>
        /// <exception cref="ArgumentNullException">Command is null.</exception>
        /// <exception cref="OperationCanceledException">Canceled; the process tree is stopped first.</exception>
        Task<WorkspaceCommandResult> RunAsync(WorkspaceCommand command, CancellationToken token);

        /// <summary>
        /// Read a file.
        /// </summary>
        /// <param name="relativePath">Path inside the workspace.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The bytes, or null when there is no such file.</returns>
        /// <exception cref="Waffle.Exceptions.WorkspacePathException">The path is not inside the workspace.</exception>
        /// <exception cref="Waffle.Exceptions.SandboxException">The file cannot be read.</exception>
        Task<byte[]?> ReadAsync(string relativePath, CancellationToken token);

        /// <summary>
        /// Create or replace a file, creating its folders.
        /// </summary>
        /// <param name="relativePath">Path inside the workspace.</param>
        /// <param name="content">Bytes to write exactly. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <exception cref="Waffle.Exceptions.WorkspacePathException">The path is not inside the workspace.</exception>
        /// <exception cref="Waffle.Exceptions.SandboxException">The file cannot be written.</exception>
        Task WriteAsync(string relativePath, byte[] content, CancellationToken token);

        /// <summary>
        /// Delete a file or a link. A link's target is left alone, and a missing file is not an error.
        /// </summary>
        /// <param name="relativePath">Path inside the workspace.</param>
        /// <param name="token">Cancellation token.</param>
        /// <exception cref="Waffle.Exceptions.WorkspacePathException">The path is not inside the workspace.</exception>
        /// <exception cref="Waffle.Exceptions.SandboxException">The file cannot be deleted, or the path is a folder.</exception>
        Task DeleteAsync(string relativePath, CancellationToken token);

        /// <summary>
        /// Record every file. Version control data, Waffle's own folder and tool caches are left out.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The snapshot.</returns>
        /// <exception cref="Waffle.Exceptions.SandboxException">The workspace cannot be read.</exception>
        Task<WorkspaceSnapshot> SnapshotAsync(CancellationToken token);
    }
}
