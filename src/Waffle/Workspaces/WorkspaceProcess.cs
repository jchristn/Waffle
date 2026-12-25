namespace Waffle.Workspaces
{
    using System;
    using System.ComponentModel;
    using System.Diagnostics;
    using System.IO;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Subjects;
    using Waffle.Telemetry;

    /// <summary>
    /// Runs one process with bounded output. Thread safe (stateless).
    /// </summary>
    internal static class WorkspaceProcess
    {
        // A background process that inherited the output keeps it open after the command itself has ended.
        private const int _DrainMs = 2000;

        internal static async Task<WorkspaceCommandResult> RunAsync(ProcessStartInfo startInfo, int timeoutSeconds, int maxOutputChars, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(startInfo);
            token.ThrowIfCancellationRequested();
            startInfo.UseShellExecute = false;
            startInfo.CreateNoWindow = true;
            startInfo.RedirectStandardInput = true;
            startInfo.RedirectStandardOutput = true;
            startInfo.RedirectStandardError = true;
            startInfo.StandardOutputEncoding = new UTF8Encoding(false);
            startInfo.StandardErrorEncoding = new UTF8Encoding(false);

            Stopwatch watch = Stopwatch.StartNew();
            using (Process process = new Process())
            using (CancellationTokenSource drain = new CancellationTokenSource())
            {
                process.StartInfo = startInfo;
                try
                {
                    process.Start();
                }
                catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException || ex is IOException)
                {
                    return new WorkspaceCommandResult { Started = false, ExitCode = -1, StandardError = "Could not start '" + startInfo.FileName + "': " + ex.Message };
                }
                using ProcessWatch watcher = new ProcessWatch(process, ProcessRunner.Observer);

                OutputTail stdout = new OutputTail(maxOutputChars);
                OutputTail stderr = new OutputTail(maxOutputChars);
                OutputTimes? times = TelemetryScope.Current.Keeps(TelemetryRecordKindEnum.WorkspaceCommand) ? new OutputTimes() : null;
                ProcessSampler sampler = new ProcessSampler();
                Task sampling = times == null ? Task.CompletedTask : sampler.RunAsync(process.Id, drain.Token);
                Task pumps = Task.WhenAll(PumpAsync(process.StandardOutput, stdout, OutputStreamEnum.Output, times, drain.Token), PumpAsync(process.StandardError, stderr, OutputStreamEnum.Error, times, drain.Token));
                WorkspaceCommandResult result = new WorkspaceCommandResult();
                using (CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromSeconds(Math.Clamp(timeoutSeconds, 1, ProcessRunner.MaxTimeoutSeconds))))
                using (CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(token, timeout.Token))
                {
                    try
                    {
                        CloseInput(process);
                        await process.WaitForExitAsync(linked.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        await StopAsync(process).ConfigureAwait(false);
                        if (token.IsCancellationRequested)
                        {
                            drain.Cancel();
                            throw new OperationCanceledException(token);
                        }
                        result.TimedOut = true;
                    }
                }

                await Task.WhenAny(pumps, Task.Delay(_DrainMs, CancellationToken.None)).ConfigureAwait(false);
                drain.Cancel();
                result.ExitCode = result.TimedOut ? -1 : process.ExitCode;
                result.StandardOutput = stdout.ToString();
                result.StandardError = stderr.ToString();
                result.StandardOutputTruncated = stdout.Truncated;
                result.StandardErrorTruncated = stderr.Truncated;
                result.OutputTruncated = stdout.Truncated || stderr.Truncated;
                if (times != null)
                {
                    await sampling.ConfigureAwait(false);
                    result.CpuMs = sampler.CpuMs;
                    result.PeakMemoryBytes = sampler.PeakMemoryBytes;
                    times.Fill(result);
                }
                result.DurationMs = watch.ElapsedMilliseconds;
                return result;
            }
        }

        private static void CloseInput(Process process)
        {
            try
            {
                process.StandardInput.Close();
            }
            catch (IOException)
            {
                // The process has already ended.
            }
        }

        private static async Task PumpAsync(StreamReader reader, OutputTail tail, OutputStreamEnum stream, OutputTimes? times, CancellationToken token)
        {
            char[] buffer = new char[4096];
            try
            {
                while (true)
                {
                    int n = await reader.ReadAsync(buffer.AsMemory(), token).ConfigureAwait(false);
                    if (n < 1) return;
                    tail.Append(buffer, n);
                    times?.Add(stream, buffer.AsSpan(0, n));
                }
            }
            catch (Exception ex) when (ex is IOException || ex is ObjectDisposedException || ex is OperationCanceledException || ex is InvalidOperationException)
            {
                // The pipe closed or draining was given up; what was read so far is kept.
            }
        }

        private static async Task StopAsync(Process process)
        {
            try
            {
                process.Kill(true);
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is Win32Exception || ex is NotSupportedException || ex is AggregateException)
            {
                // Already ended, or part of the tree ended while it was being stopped.
            }
            using (CancellationTokenSource limit = new CancellationTokenSource(5000))
            {
                try
                {
                    await process.WaitForExitAsync(limit.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    // The system has not confirmed the end within 5 seconds; there is nothing further to do.
                }
            }
        }
    }
}
