namespace Waffle.Cli.Commands
{
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cli.Arguments;

    /// <summary>
    /// One CLI command.
    /// </summary>
    public interface ICliCommand
    {
        /// <summary>
        /// Command name, for example run.
        /// </summary>
        string Name { get; }

        /// <summary>
        /// One-line purpose.
        /// </summary>
        string Summary { get; }

        /// <summary>
        /// Usage line after "waffle", for example "run --model &lt;name&gt; [options]".
        /// </summary>
        string UsageLine { get; }

        /// <summary>
        /// Option table.
        /// </summary>
        /// <returns>Options.</returns>
        List<OptionDefinition> Options();

        /// <summary>
        /// Most positional arguments the command takes; more is bad usage.
        /// </summary>
        int MaxPositionals { get; }

        /// <summary>
        /// Execute the command.
        /// </summary>
        /// <param name="env">Environment.</param>
        /// <param name="args">Parsed arguments.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Exit code.</returns>
        /// <exception cref="CliUsageException">Bad usage (exit 2).</exception>
        Task<int> ExecuteAsync(CliEnvironment env, ParsedArguments args, CancellationToken token);
    }
}
