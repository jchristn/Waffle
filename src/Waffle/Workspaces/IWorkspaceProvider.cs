namespace Waffle.Workspaces
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Creates workspaces. Must be safe to call from several trials at once.
    /// </summary>
    public interface IWorkspaceProvider
    {
        /// <summary>
        /// Create an empty workspace. The caller disposes it.
        /// </summary>
        /// <param name="label">What it is for, such as python/fix-bug. Only for messages and names. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The workspace.</returns>
        /// <exception cref="ArgumentNullException">Label is null.</exception>
        /// <exception cref="Waffle.Exceptions.SandboxException">The workspace cannot be created.</exception>
        /// <exception cref="Waffle.Exceptions.WorkspaceUnavailableException">Its computer cannot be reached.</exception>
        Task<IWorkspace> CreateAsync(string label, CancellationToken token);
    }
}
