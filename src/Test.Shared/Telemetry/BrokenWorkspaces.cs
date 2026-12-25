namespace Test.Shared.Telemetry
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Workspaces;

    /// <summary>
    /// A host's provider that fails in a way Waffle does not know.
    /// </summary>
    public sealed class BrokenWorkspaces : IWorkspaceProvider
    {
        /// <inheritdoc />
        public Task<IWorkspace> CreateAsync(string label, CancellationToken token)
        {
            throw new InvalidOperationException("no room for " + label);
        }
    }
}
