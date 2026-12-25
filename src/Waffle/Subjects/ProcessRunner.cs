namespace Waffle.Subjects
{
    using System;
    using System.ComponentModel;
    using System.Diagnostics;
    using System.IO;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;

    /// <summary>
    /// Runs an external process without a shell: arguments go through ProcessStartInfo.ArgumentList, input through
    /// stdin. Kills the whole process tree on timeout or cancellation. Thread safe (stateless).
    /// </summary>
    public static class ProcessRunner
    {
        /// <summary>
        /// Longest time limit in seconds: 24 days. A longer one is cut to this.
        /// </summary>
        public const int MaxTimeoutSeconds = 24 * 24 * 60 * 60;

        /// <summary>
        /// Characters kept of each output stream. The rest is read and dropped.
        /// </summary>
        public const int MaxOutputChars = 128 * 1024 * 1024;

        private static readonly AsyncLocal<IProcessObserver?> _Observer = new AsyncLocal<IProcessObserver?>();

        /// <summary>
        /// Learns about the processes started in the current asynchronous flow and what it calls, or null.
        /// </summary>
        public static IProcessObserver? Observer
        {
            get { return _Observer.Value; }
            set { _Observer.Value = value; }
        }

        /// <summary>
        /// Run a process to completion.
        /// </summary>
        /// <param name="startInfo">Start info. Redirection and UseShellExecute are set by this method. Not null.</param>
        /// <param name="standardInput">Text written to stdin, or null to close stdin immediately.</param>
        /// <param name="timeoutSeconds">Timeout in seconds, clamped to 1 to MaxTimeoutSeconds.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The result; TimedOut is set instead of throwing on timeout.</returns>
        /// <exception cref="ArgumentNullException">Start info is null.</exception>
        /// <exception cref="SubjectException">The process could not be started.</exception>
        /// <exception cref="OperationCanceledException">Canceled; the process tree is killed first.</exception>
        public static Task<ProcessRunResult> RunAsync(ProcessStartInfo startInfo, string? standardInput, int timeoutSeconds, CancellationToken token)
        {
            return RunAsync(startInfo, standardInput, timeoutSeconds, null, token);
        }

        internal static async Task<ProcessRunResult> RunAsync(ProcessStartInfo startInfo, string? standardInput, int timeoutSeconds, ProcessTrace? trace, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(startInfo);
            timeoutSeconds = Math.Clamp(timeoutSeconds, 1, MaxTimeoutSeconds);
            startInfo.UseShellExecute = false;
            startInfo.RedirectStandardInput = true;
            startInfo.RedirectStandardOutput = true;
            startInfo.RedirectStandardError = true;
            startInfo.StandardOutputEncoding = new UTF8Encoding(false);
            startInfo.StandardErrorEncoding = new UTF8Encoding(false);
            startInfo.CreateNoWindow = true;

            using (Process process = new Process())
            {
                process.StartInfo = startInfo;
                try
                {
                    trace?.Starting();
                    process.Start();
                    trace?.Started();
                }
                catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException || ex is FileNotFoundException)
                {
                    throw new SubjectException("Could not start '" + startInfo.FileName + "': " + ex.Message, ex);
                }
                using ProcessWatch watch = new ProcessWatch(process, Observer);

                Task<string> stdout = trace == null ? ReadAsync(process.StandardOutput) : trace.ReadAsync(process.StandardOutput);
                Task<string> stderr = ReadAsync(process.StandardError);

                try
                {
                    if (!String.IsNullOrEmpty(standardInput))
                    {
                        process.StandardInput.NewLine = "\n";
                        await process.StandardInput.WriteAsync(standardInput.AsMemory(), token).ConfigureAwait(false);
                        await process.StandardInput.FlushAsync(token).ConfigureAwait(false);
                    }
                    process.StandardInput.Close();
                }
                catch (IOException)
                {
                    // The process exited before reading all of its input.
                }

                ProcessRunResult result = new ProcessRunResult();
                using (CancellationTokenSource timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds)))
                using (CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(token, timeoutCts.Token))
                {
                    try
                    {
                        await process.WaitForExitAsync(linked.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        Kill(process);
                        if (token.IsCancellationRequested) throw;
                        result.TimedOut = true;
                    }
                }

                if (result.TimedOut)
                {
                    result.ExitCode = -1;
                    result.StandardOutput = await SafeRead(stdout).ConfigureAwait(false);
                    result.StandardError = await SafeRead(stderr).ConfigureAwait(false);
                    return result;
                }

                result.ExitCode = process.ExitCode;
                result.StandardOutput = await SafeRead(stdout).ConfigureAwait(false);
                result.StandardError = await SafeRead(stderr).ConfigureAwait(false);
                return result;
            }
        }

        /// <summary>
        /// Shorten text for an error message.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <param name="max">Maximum characters. Below zero counts as zero.</param>
        /// <returns>Shortened text.</returns>
        public static string Excerpt(string? text, int max)
        {
            if (String.IsNullOrEmpty(text)) return "";
            string t = text.Trim();
            max = Guard.AtLeastZero(max);
            return t.Length <= max ? t : t.Substring(0, max) + "...";
        }

        // Reads to the end, so that the process never waits for a full pipe, and keeps the first part of a very long output.
        private static async Task<string> ReadAsync(TextReader from)
        {
            StringBuilder text = new StringBuilder();
            char[] buffer = new char[8192];
            int read;
            while ((read = await from.ReadAsync(buffer).ConfigureAwait(false)) > 0) text.Append(buffer, 0, Math.Min(read, MaxOutputChars - text.Length));
            return text.ToString();
        }

        private static void Kill(Process process)
        {
            try
            {
                if (!process.HasExited) process.Kill(true);
            }
            catch (Exception)
            {
                // Already exited or not killable; nothing more to do.
            }
        }

        private static async Task<string> SafeRead(Task<string> task)
        {
            try
            {
                Task done = await Task.WhenAny(task, Task.Delay(5000)).ConfigureAwait(false);
                if (done == task) return await task.ConfigureAwait(false);
                return "";
            }
            catch (Exception)
            {
                return "";
            }
        }
    }
}
