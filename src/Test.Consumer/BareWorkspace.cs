namespace Test.Consumer
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Workspaces;

    /// <summary>
    /// The least a workspace can do: run, read and write, on a computer that can go away.
    /// </summary>
    internal sealed class BareWorkspace : IWorkspace
    {
        private readonly Dictionary<string, byte[]> _Files = new Dictionary<string, byte[]>(StringComparer.Ordinal);

        internal bool Away { get; set; } = false;

        public string Id
        {
            get { return "bare"; }
        }

        public string HostLabel
        {
            get { return "consumer"; }
        }

        public string? LocalPath
        {
            get { return null; }
        }

        public Task<WorkspaceCommandResult> RunAsync(WorkspaceCommand command, CancellationToken token)
        {
            Reach();
            return Task.FromResult(new WorkspaceCommandResult { ExitCode = 0 });
        }

        public Task<byte[]?> ReadAsync(string relativePath, CancellationToken token)
        {
            Reach();
            byte[]? content;
            return Task.FromResult(_Files.TryGetValue(relativePath, out content) ? content : null);
        }

        public Task WriteAsync(string relativePath, byte[] content, CancellationToken token)
        {
            Reach();
            _Files[relativePath] = content;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            return ValueTask.CompletedTask;
        }

        private void Reach()
        {
            if (Away) throw new WorkspaceUnavailableException("The computer is away.");
        }
    }
}
