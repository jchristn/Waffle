namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Workspaces;

    /// <summary>
    /// Writes to a workspace and remembers what was there before, so everything can be put back. Restoring ignores
    /// cancellation and carries on after a failure. Not thread safe; use one per grading.
    /// </summary>
    internal sealed class WorkspaceRestorer
    {
        private readonly IWorkspace _Workspace;
        private readonly List<string> _Order = new List<string>();
        private readonly Dictionary<string, byte[]?> _Originals = new Dictionary<string, byte[]?>(StringComparer.Ordinal);

        internal WorkspaceRestorer(IWorkspace workspace)
        {
            ArgumentNullException.ThrowIfNull(workspace);
            _Workspace = workspace;
        }

        internal async Task WriteAsync(string path, byte[] content, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(path);
            if (!_Originals.ContainsKey(path))
            {
                byte[]? original = await _Workspace.ReadAsync(path, token).ConfigureAwait(false);
                // Recorded before the write: a write that is canceled half way may still have happened.
                _Originals[path] = original;
                _Order.Add(path);
            }
            await _Workspace.WriteAsync(path, content, token).ConfigureAwait(false);
        }

        internal async Task WriteFolderAsync(TaskPack pack, string? folder, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(pack);
            if (folder == null) return;
            foreach (string file in pack.FilesIn(folder)) await WriteAsync(file, pack.ReadFile(folder + "/" + file), token).ConfigureAwait(false);
        }

        internal async Task<List<string>> RestoreAsync()
        {
            List<string> problems = new List<string>();
            for (int i = _Order.Count - 1; i >= 0; i--)
            {
                string path = _Order[i];
                byte[]? original = _Originals[path];
                try
                {
                    if (original == null) await _Workspace.DeleteAsync(path, CancellationToken.None).ConfigureAwait(false);
                    else await _Workspace.WriteAsync(path, original, CancellationToken.None).ConfigureAwait(false);
                }
                catch (SandboxException ex)
                {
                    problems.Add(path + ": " + ex.Message);
                }
            }
            _Order.Clear();
            _Originals.Clear();
            return problems;
        }
    }
}
