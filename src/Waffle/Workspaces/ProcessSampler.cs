namespace Waffle.Workspaces
{
    using System;
    using System.ComponentModel;
    using System.Diagnostics;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Reads the processor time and memory of a running process at intervals, because most systems forget both when the process
    /// ends. The readings leave out child processes and whatever happened after the last one.
    /// </summary>
    internal sealed class ProcessSampler
    {
        private const int _IntervalMs = 50;
        private double? _CpuMs = null;
        private long? _PeakMemoryBytes = null;

        internal double? CpuMs
        {
            get { return _CpuMs; }
            private set { _CpuMs = Guard.AtLeastZero(value); }
        }

        internal long? PeakMemoryBytes
        {
            get { return _PeakMemoryBytes; }
            private set { _PeakMemoryBytes = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Read until the process ends or the token is canceled.
        /// </summary>
        internal async Task RunAsync(int processId, CancellationToken token)
        {
            try
            {
                // An object of its own: refreshing the one that waits for the end would race with it.
                using (Process process = Process.GetProcessById(processId))
                {
                    while (!token.IsCancellationRequested)
                    {
                        await Task.Delay(_IntervalMs, token).ConfigureAwait(false);
                        process.Refresh();
                        if (process.HasExited) return;
                        long memory = process.WorkingSet64;
                        double cpu = process.TotalProcessorTime.TotalMilliseconds;
                        if (memory > 0) PeakMemoryBytes = Math.Max(PeakMemoryBytes ?? 0, memory);
                        CpuMs = Math.Max(CpuMs ?? 0, cpu);
                    }
                }
            }
            catch (Exception ex) when (ex is OperationCanceledException || ex is ArgumentException || ex is InvalidOperationException || ex is Win32Exception || ex is NotSupportedException)
            {
                // The process has ended or may not be read; the readings so far stand.
            }
        }
    }
}
