namespace Test.Shared.Packs
{
    using System;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Packs;
    using Waffle.Workspaces;

    /// <summary>
    /// Checks and shortcuts for the workspace and pack suites.
    /// </summary>
    public static class PackAssert
    {
        /// <summary>
        /// Fail unless the call throws.
        /// </summary>
        /// <typeparam name="T">Expected exception, or a base of it.</typeparam>
        /// <param name="action">Call.</param>
        /// <param name="what">What is tested.</param>
        /// <returns>The exception.</returns>
        public static async Task<T> ThrowsAsync<T>(Func<Task> action, string what) where T : Exception
        {
            ArgumentNullException.ThrowIfNull(action);
            try
            {
                await action().ConfigureAwait(false);
            }
            catch (T ex)
            {
                return ex;
            }
            throw new InvalidOperationException(what + ": expected " + typeof(T).Name + ", but nothing was thrown.");
        }

        /// <summary>
        /// Fail unless the text contains a part.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <param name="part">Part.</param>
        /// <param name="what">What is tested.</param>
        public static void Contains(string? text, string part, string what)
        {
            if (text == null || !text.Contains(part, StringComparison.Ordinal)) throw new InvalidOperationException(what + ": expected \"" + part + "\" in \"" + text + "\".");
        }

        /// <summary>
        /// Fail unless the result has the outcome.
        /// </summary>
        /// <param name="expected">Outcome.</param>
        /// <param name="result">Result.</param>
        public static void Outcome(TaskOutcomeEnum expected, TaskResult result)
        {
            ArgumentNullException.ThrowIfNull(result);
            if (result.Outcome != expected) throw new InvalidOperationException("Expected " + expected + " but was " + result.Outcome + ": " + result.Reason + " " + String.Join(" | ", result.Commands.Select(c => c.Command + " -> " + c.ExitCode + " " + c.Output)));
        }

        /// <summary>
        /// A new workspace in a temporary folder, deleted when disposed.
        /// </summary>
        /// <param name="token">Token.</param>
        /// <returns>Workspace.</returns>
        public static Task<IWorkspace> NewAsync(CancellationToken token)
        {
            return new LocalWorkspaceProvider().CreateAsync("test", token);
        }

        /// <summary>
        /// Read a text file, or null when it is missing.
        /// </summary>
        /// <param name="workspace">Workspace.</param>
        /// <param name="path">Path.</param>
        /// <returns>Text.</returns>
        public static async Task<string?> ReadAsync(IWorkspace workspace, string path)
        {
            ArgumentNullException.ThrowIfNull(workspace);
            byte[]? bytes = await workspace.ReadAsync(path, CancellationToken.None).ConfigureAwait(false);
            return bytes == null ? null : Encoding.UTF8.GetString(bytes);
        }

        /// <summary>
        /// Write a text file.
        /// </summary>
        /// <param name="workspace">Workspace.</param>
        /// <param name="path">Path.</param>
        /// <param name="text">Text.</param>
        /// <returns>Task.</returns>
        public static Task WriteAsync(IWorkspace workspace, string path, string text)
        {
            ArgumentNullException.ThrowIfNull(workspace);
            return workspace.WriteAsync(path, Encoding.UTF8.GetBytes(text), CancellationToken.None);
        }

        /// <summary>
        /// A command that runs a script with sh.
        /// </summary>
        /// <param name="script">Script.</param>
        /// <returns>Command.</returns>
        public static WorkspaceCommand Sh(string script)
        {
            return new WorkspaceCommand("sh", new string[] { "-c", script });
        }

        /// <summary>
        /// Whether a process exists. A process that has ended but was not collected yet counts as gone.
        /// </summary>
        /// <param name="id">Process id.</param>
        /// <returns>True when it runs.</returns>
        public static bool IsRunning(int id)
        {
            try
            {
                using (System.Diagnostics.Process p = System.Diagnostics.Process.GetProcessById(id)) return !p.HasExited;
            }
            catch (ArgumentException)
            {
                return false;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }

        /// <summary>
        /// Wait until a condition holds, or fail after ten seconds.
        /// </summary>
        /// <param name="condition">Condition.</param>
        /// <param name="what">What is awaited.</param>
        /// <returns>Task.</returns>
        public static async Task UntilAsync(Func<bool> condition, string what)
        {
            ArgumentNullException.ThrowIfNull(condition);
            for (int i = 0; i < 400; i++)
            {
                if (condition()) return;
                await Task.Delay(25).ConfigureAwait(false);
            }
            throw new InvalidOperationException("Timed out waiting: " + what);
        }
    }
}
