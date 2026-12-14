namespace Test.Shared.Tui
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Cli;
    using Waffle.Cli.Tui;
    using Waffle.Cli.Tui.Services;
    using Waffle.Exceptions;
    using Waffle.Subjects;

    /// <summary>
    /// RunManager: queueing, concurrency, cancel, shared seeds, report files and failures, with stub subjects.
    /// </summary>
    public static class RunManagerTests
    {
        /// <summary>
        /// A run with the echo subject completes, writes JSON and Markdown to the results folder and raises Finished.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task EnqueueCompletes(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost())
            {
                host.Context.Options.Env.SubjectFactoryOverride = CliHarness.Echo(null, null);
                List<RunHandle> finished = new List<RunHandle>();
                host.Shell.Runs.Finished += r => finished.Add(r);
                RunHandle run = host.Shell.Runs.Enqueue(EvaluateTestSupport.Draft("echo-a"));
                TuiAssert.True(run.State == RunStateEnum.Running, "A free slot must start the run at once, got " + run.State + ".");
                await EvaluateTestSupport.WaitAsync(host, () => !run.IsActive, "the echo run", token).ConfigureAwait(false);
                TuiAssert.True(run.State == RunStateEnum.Completed, "Expected Completed, got " + run.State + ": " + run.Error);
                TuiAssert.True(finished.Count == 1 && ReferenceEquals(finished[0], run), "Finished must be raised once.");
                TuiAssert.True(run.ReportPath != null && File.Exists(run.ReportPath), "The JSON report must exist.");
                TuiAssert.True(File.Exists(Path.ChangeExtension(run.ReportPath!, ".md")), "The Markdown report must exist.");
                TuiAssert.True(String.Equals(Path.GetDirectoryName(run.ReportPath), Path.GetFullPath(host.Context.ResultsDirectory).TrimEnd(Path.DirectorySeparatorChar), StringComparison.Ordinal)
                    || run.ReportPath!.StartsWith(host.Context.ResultsDirectory, StringComparison.Ordinal), "The report must be in the results folder, got " + run.ReportPath + ".");
                TuiAssert.True(run.Report != null && run.Report.Subject.Model == "echo-a", "The report must name the model.");
                TuiAssert.True(run.Progress != null && run.Progress.CompletedTrials > 0, "Progress must be recorded.");
                TuiAssert.True(run.FailureCount > 0 && run.Failures.Count > 0, "The echo subject must fail checks.");
                TuiAssert.True(host.Shell.Reports.Items.Any(i => i.Path == run.ReportPath), "The report index must learn about the new report.");

                RunHandle second = host.Shell.Runs.Enqueue(EvaluateTestSupport.Draft("echo-a"));
                await EvaluateTestSupport.WaitAsync(host, () => !second.IsActive, "the second run", token).ConfigureAwait(false);
                TuiAssert.True(second.ReportPath != null && second.ReportPath != run.ReportPath, "A second report must not overwrite the first.");
            }
        }

        /// <summary>
        /// With concurrency 1 the second run waits in the queue, then starts when the first ends.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task ConcurrencyQueues(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost())
            {
                TaskCompletionSource<bool> gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                host.Context.Options.Env.SubjectFactoryOverride = EvaluateTestSupport.Gated(gate);
                host.Shell.Runs.Concurrency = 1;
                RunHandle a = host.Shell.Runs.Enqueue(EvaluateTestSupport.Draft("gate-a"));
                RunHandle b = host.Shell.Runs.Enqueue(EvaluateTestSupport.Draft("gate-b"));
                host.Render();
                TuiAssert.True(a.State == RunStateEnum.Running && b.State == RunStateEnum.Queued, "Expected Running and Queued, got " + a.State + " and " + b.State + ".");
                TuiAssert.True(host.Shell.Runs.RunningCount == 1 && host.Shell.Runs.QueuedCount == 1, "Counts must be 1 running and 1 queued.");
                TuiAssert.Contains(host.Render(), "1 running, 1 queued", "Header activity");
                gate.SetResult(true);
                await EvaluateTestSupport.WaitAsync(host, () => !a.IsActive && !b.IsActive, "both runs", token).ConfigureAwait(false);
                TuiAssert.True(a.State == RunStateEnum.Completed && b.State == RunStateEnum.Completed, "Both runs must complete, got " + a.State + " and " + b.State + ".");
                TuiAssert.True(b.StartedUtc >= a.FinishedUtc, "The queued run must start after the first finished.");
            }
        }

        /// <summary>
        /// Cancel a queued run (at once) and a running run (after its requests stop).
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task CancelQueuedAndRunning(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost())
            {
                TaskCompletionSource<bool> gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                host.Context.Options.Env.SubjectFactoryOverride = EvaluateTestSupport.Gated(gate);
                host.Shell.Runs.Concurrency = 1;
                List<RunHandle> finished = new List<RunHandle>();
                host.Shell.Runs.Finished += r => finished.Add(r);
                RunHandle a = host.Shell.Runs.Enqueue(EvaluateTestSupport.Draft("gate-a"));
                RunHandle b = host.Shell.Runs.Enqueue(EvaluateTestSupport.Draft("gate-b"));
                TuiAssert.True(host.Shell.Runs.Cancel(b), "Cancel must accept a queued run.");
                TuiAssert.True(b.State == RunStateEnum.Canceled && b.FinishedUtc != null, "A queued run must cancel at once.");
                TuiAssert.True(finished.Contains(b), "Finished must be raised for a canceled queued run.");
                TuiAssert.True(!host.Shell.Runs.Remove(a), "An active run must not be removable.");
                TuiAssert.True(host.Shell.Runs.Cancel(a), "Cancel must accept a running run.");
                await EvaluateTestSupport.WaitAsync(host, () => !a.IsActive, "the running run to stop", token).ConfigureAwait(false);
                TuiAssert.True(a.State == RunStateEnum.Canceled, "Expected Canceled, got " + a.State + ": " + a.Error);
                TuiAssert.True(!host.Shell.Runs.Cancel(a), "Cancel of a finished run must return false.");
                TuiAssert.True(host.Shell.Runs.Remove(a) && host.Shell.Runs.Runs.Count == 1, "A finished run must be removable.");
                TuiAssert.True(host.Shell.Runs.ClearFinished() == 1 && host.Shell.Runs.Runs.Count == 0, "ClearFinished must remove the rest.");
                gate.TrySetResult(true);
            }
        }

        /// <summary>
        /// A batch gives every run the same seed: the first draft's, or a new one; rerun keeps it.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task BatchSharesSeed(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost())
            {
                host.Context.Options.Env.SubjectFactoryOverride = CliHarness.Echo(null, null);
                List<RunHandle> runs = host.Shell.Runs.EnqueueBatch(new[] { EvaluateTestSupport.Draft("m1"), EvaluateTestSupport.Draft("m2"), EvaluateTestSupport.Draft("m3") });
                TuiAssert.True(runs.Count == 3 && runs.All(r => r.Draft.Seed != null), "Every run of a batch must have a seed.");
                TuiAssert.True(runs.Select(r => r.Draft.Seed).Distinct().Count() == 1, "A batch must share one seed.");
                TuiAssert.True(runs[0].State == RunStateEnum.Running && runs[1].State == RunStateEnum.Queued, "Default concurrency 1 must queue the rest.");
                await EvaluateTestSupport.WaitAsync(host, () => runs.All(r => !r.IsActive), "the batch", token).ConfigureAwait(false);
                TuiAssert.True(runs.All(r => r.Report != null && r.Report.Settings.Seed == runs[0].Draft.Seed), "Every report must carry the shared seed.");
                RunHandle again = host.Shell.Runs.Rerun(runs[1]);
                TuiAssert.True(again.Draft.Seed == runs[0].Draft.Seed && again.Model == "m2", "Rerun must keep the model and the seed.");

                EvaluationDraft seeded = EvaluateTestSupport.Draft("m4");
                seeded.Seed = 4242;
                List<RunHandle> fixedSeed = host.Shell.Runs.EnqueueBatch(new[] { seeded, EvaluateTestSupport.Draft("m5") });
                TuiAssert.True(fixedSeed.All(r => r.Draft.Seed == 4242), "A batch must use the first draft's seed when set.");
                host.Shell.Runs.CancelAll();
                await EvaluateTestSupport.WaitAsync(host, () => host.Shell.Runs.RunningCount == 0 && host.Shell.Runs.QueuedCount == 0, "cancel all", token).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// A subject that cannot be built fails the run with its message, and the queue moves on; a subject that
        /// throws on requests records errors on the timeline.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task FailurePath(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost())
            {
                host.Context.Options.Env.SubjectFactoryOverride = spec =>
                {
                    if (spec.Model == "broken") throw new WaffleConfigurationException("No such provider for broken.");
                    return new SubjectBuildResult { Subject = new Test.Shared.Cli.EchoSubject(spec.Model) { FailEvery = 1 } };
                };
                List<RunHandle> finished = new List<RunHandle>();
                host.Shell.Runs.Finished += r => finished.Add(r);
                RunHandle bad = host.Shell.Runs.Enqueue(EvaluateTestSupport.Draft("broken"));
                RunHandle throwing = host.Shell.Runs.Enqueue(EvaluateTestSupport.Draft("throws"));
                await EvaluateTestSupport.WaitAsync(host, () => !bad.IsActive && !throwing.IsActive, "both runs", token).ConfigureAwait(false);
                TuiAssert.True(bad.State == RunStateEnum.Failed, "Expected Failed, got " + bad.State + ".");
                TuiAssert.True(bad.Error != null && bad.Error.Contains("No such provider", StringComparison.Ordinal), "The error must be kept, got " + bad.Error + ".");
                TuiAssert.True(bad.Report == null && bad.ReportPath == null, "A failed run has no report.");
                TuiAssert.True(finished.Contains(bad) && finished.Contains(throwing), "Finished must be raised for both runs.");
                TuiAssert.True(throwing.State != RunStateEnum.Running && throwing.Failures.Any(f => f.IsError), "Request errors must appear as failures, state " + throwing.State + ".");
                TuiAssert.True(bad.Describe() == "Failed", "Describe must say Failed, got " + bad.Describe() + ".");
            }
        }
    }
}
