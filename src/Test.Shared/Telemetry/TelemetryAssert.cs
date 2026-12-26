namespace Test.Shared.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Waffle.Telemetry;

    /// <summary>
    /// Checks shared by the telemetry suites.
    /// </summary>
    public static class TelemetryAssert
    {
        /// <summary>
        /// The parts of a trial add up to its duration, and those of the model's time to that time.
        /// </summary>
        /// <param name="trial">Record of a trial that has ended. Not null.</param>
        public static void Times(TrialTelemetry trial)
        {
            ArgumentNullException.ThrowIfNull(trial);
            double model = (trial.FirstOutputWaitMs ?? 0) + (trial.GeneratingMs ?? 0) + (trial.ResponseMs ?? 0);
            double sum = (trial.QueueMs ?? 0) + (trial.SetupMs ?? 0) + (trial.RequestWaitMs ?? 0) + (trial.RetryWaitMs ?? 0) + model + (trial.ToolMs ?? 0) + (trial.GradingMs ?? 0) + (trial.CleanupMs ?? 0) + (trial.OtherMs ?? 0);
            CoreAssert.True(trial.DurationMs != null && trial.OtherMs != null, trial.Id + " has no duration or no rest");
            CoreAssert.True(Math.Abs(trial.DurationMs!.Value - sum) < 0.01, trial.Id + " took " + trial.DurationMs + " ms, but its parts add up to " + sum);
            CoreAssert.True(Math.Abs((trial.ModelMs ?? 0) - model) < 0.01, trial.Id + " has " + trial.ModelMs + " ms of the model, but its parts add up to " + model);
        }

        /// <summary>
        /// The records form a complete tree: parents first, sequences rising, everything ended, every field explained, and the
        /// times of every trial add up.
        /// </summary>
        /// <param name="records">Records as delivered.</param>
        public static void Tree(IEnumerable<TelemetryRecord> records)
        {
            foreach (TrialTelemetry t in Final<TrialTelemetry>(records)) Times(t);
            TraceValidator v = new TraceValidator();
            foreach (TelemetryRecord r in records) v.Add(r);
            v.Finish(true);
            CoreAssert.True(v.ProblemCount == 0, v.ProblemCount + " problem(s): " + String.Join(" ", v.Problems.Take(8)));
        }

        /// <summary>
        /// Final records of one kind.
        /// </summary>
        /// <typeparam name="T">Kind.</typeparam>
        /// <param name="records">Records.</param>
        /// <returns>Records whose work has ended.</returns>
        public static List<T> Final<T>(IEnumerable<TelemetryRecord> records) where T : TelemetryRecord
        {
            return records.Where(r => r.GetType() == typeof(T) && r.Status != TelemetryStatusEnum.Running).Cast<T>().ToList();
        }

        /// <summary>
        /// Run a test in a folder of its own, removed afterwards.
        /// </summary>
        /// <param name="test">Test.</param>
        /// <returns>Task.</returns>
        public static async Task InFolderAsync(Func<string, Task> test)
        {
            string folder = Path.Combine(Path.GetTempPath(), "waffle-telemetry-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                await test(folder).ConfigureAwait(false);
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        /// <summary>
        /// Read a trace file.
        /// </summary>
        /// <param name="path">Path.</param>
        /// <param name="raw">Whether to keep records of work that had begun.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Records.</returns>
        public static async Task<List<TelemetryRecord>> ReadAsync(string path, bool raw, CancellationToken token)
        {
            List<TelemetryRecord> ret = new List<TelemetryRecord>();
            using (TraceReader reader = TraceReader.Open(path))
                await foreach (TelemetryRecord r in (raw ? reader.ReadRawAsync(token) : reader.ReadAsync(token)).ConfigureAwait(false)) ret.Add(r);
            return ret;
        }
    }
}
