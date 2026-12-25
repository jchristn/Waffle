namespace Test.Consumer
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Workspaces;

    /// <summary>
    /// The host's own workspace: files in memory, and one command, which passes when a file has the given text.
    /// </summary>
    internal sealed class MemoryWorkspace : IWorkspace, IWorkspaceSnapshots, IWorkspaceDeletes, IWorkspaceProvider
    {
        private readonly Dictionary<string, byte[]> _Files = new Dictionary<string, byte[]>(StringComparer.Ordinal);

        public string Id
        {
            get { return "memory"; }
        }

        public string HostLabel
        {
            get { return "consumer"; }
        }

        public string? LocalPath
        {
            get { return null; }
        }

        internal int Commands { get; private set; } = 0;

        public Task<IWorkspace> CreateAsync(string label, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            return Task.FromResult<IWorkspace>(new MemoryWorkspace());
        }

        public Task<WorkspaceCommandResult> RunAsync(WorkspaceCommand command, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(command);
            token.ThrowIfCancellationRequested();
            Commands++;
            byte[]? content;
            bool same = command.Arguments.Count == 2 && _Files.TryGetValue(command.Arguments[0], out content) && System.Text.Encoding.UTF8.GetString(content).Trim() == command.Arguments[1];
            return Task.FromResult(new WorkspaceCommandResult { ExitCode = same ? 0 : 1, StandardOutput = same ? "same" : "different" });
        }

        public Task<byte[]?> ReadAsync(string relativePath, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(relativePath);
            token.ThrowIfCancellationRequested();
            byte[]? content;
            return Task.FromResult(_Files.TryGetValue(relativePath, out content) ? content.ToArray() : null);
        }

        public Task WriteAsync(string relativePath, byte[] content, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(relativePath);
            ArgumentNullException.ThrowIfNull(content);
            token.ThrowIfCancellationRequested();
            _Files[relativePath] = content.ToArray();
            return Task.CompletedTask;
        }

        public Task DeleteAsync(string relativePath, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(relativePath);
            token.ThrowIfCancellationRequested();
            _Files.Remove(relativePath);
            return Task.CompletedTask;
        }

        public Task<WorkspaceSnapshot> SnapshotAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            WorkspaceSnapshot ret = new WorkspaceSnapshot();
            foreach (KeyValuePair<string, byte[]> f in _Files)
                ret.Files[f.Key] = new WorkspaceFile { Path = f.Key, Length = f.Value.Length, Hash = Convert.ToHexString(SHA256.HashData(f.Value)).ToLowerInvariant(), Content = f.Value.ToArray() };
            return Task.FromResult(ret);
        }

        public ValueTask DisposeAsync()
        {
            return ValueTask.CompletedTask;
        }
    }
}
