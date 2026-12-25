namespace Test.Shared.Runner
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Runner.Service;
    using Waffle.Subjects;

    /// <summary>
    /// Records the programs that an installer would run and starts none.
    /// </summary>
    public sealed class FakeServiceCommand : IRunnerServiceCommand
    {
        /// <summary>
        /// Command lines.
        /// </summary>
        public List<string> Lines { get; } = new List<string>();

        /// <summary>
        /// Gives the exit code of a command line. Not null.
        /// </summary>
        public Func<string, int> ExitCode { get; set; } = line => 0;

        /// <inheritdoc />
        public Task<ProcessRunResult> RunAsync(string file, IReadOnlyList<string> arguments, CancellationToken token)
        {
            string line = file + " " + String.Join(" ", arguments);
            Lines.Add(line);
            return Task.FromResult(new ProcessRunResult { ExitCode = ExitCode(line), StandardOutput = file == "id" ? "501\n" : "", StandardError = ExitCode(line) == 0 ? "" : "no such thing" });
        }
    }
}
