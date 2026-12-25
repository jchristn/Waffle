namespace Waffle.Runner.Service
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Runner.Protocol;
    using Waffle.Subjects;

    /// <summary>
    /// Runs programs of the operating system, for at most 60 seconds each. Thread safe.
    /// </summary>
    public class RunnerServiceCommand : IRunnerServiceCommand
    {
        /// <inheritdoc />
        public Task<ProcessRunResult> RunAsync(string file, IReadOnlyList<string> arguments, CancellationToken token)
        {
            RunnerGuard.Text(file, 4096, nameof(file));
            RunnerGuard.NoNulls(arguments, nameof(arguments));
            ProcessStartInfo info = new ProcessStartInfo(file);
            foreach (string a in arguments) info.ArgumentList.Add(a);
            return ProcessRunner.RunAsync(info, null, 60, token);
        }
    }
}
