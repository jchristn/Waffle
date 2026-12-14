namespace Test.Shared.Tui
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cli.Tui;
    using Waffle.Subjects;

    /// <summary>
    /// Helpers for the run manager and Evaluate screen tests.
    /// </summary>
    public static class EvaluateTestSupport
    {
        /// <summary>
        /// A quick one-dimension draft.
        /// </summary>
        /// <param name="model">Model.</param>
        /// <returns>Draft.</returns>
        public static EvaluationDraft Draft(string model)
        {
            return new EvaluationDraft { Model = model, Depth = "quick", Selection = new List<string> { "output" }, Concurrency = 4 };
        }

        /// <summary>
        /// Builds a GateSubject for every spec.
        /// </summary>
        /// <param name="gate">Gate.</param>
        /// <returns>Factory.</returns>
        public static Func<SubjectSpec, SubjectBuildResult> Gated(TaskCompletionSource<bool> gate)
        {
            return spec => new SubjectBuildResult { Subject = new GateSubject(spec.Model, gate) };
        }

        /// <summary>
        /// Render (which runs posted work) until the condition holds.
        /// </summary>
        /// <param name="host">Host.</param>
        /// <param name="condition">Condition.</param>
        /// <param name="what">What is awaited, for the failure message.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="InvalidOperationException">Timed out.</exception>
        public static async Task WaitAsync(TuiTestHost host, Func<bool> condition, string what, CancellationToken token)
        {
            Stopwatch sw = Stopwatch.StartNew();
            while (sw.Elapsed < TimeSpan.FromSeconds(60))
            {
                host.Render();
                if (condition()) return;
                await Task.Delay(15, token).ConfigureAwait(false);
            }
            throw new InvalidOperationException("Timed out waiting for " + what + ".");
        }
    }
}
