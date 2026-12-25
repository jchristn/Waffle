namespace Waffle.Runner.Service
{
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Subjects;

    /// <summary>
    /// Runs a program of the operating system. Tests replace it, so that no service is installed.
    /// </summary>
    public interface IRunnerServiceCommand
    {
        /// <summary>
        /// Run a program and wait for it.
        /// </summary>
        /// <param name="file">Program. Not empty.</param>
        /// <param name="arguments">Arguments. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Result.</returns>
        Task<ProcessRunResult> RunAsync(string file, IReadOnlyList<string> arguments, CancellationToken token);
    }
}
