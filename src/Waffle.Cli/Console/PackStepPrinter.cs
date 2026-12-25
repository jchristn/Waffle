namespace Waffle.Cli.Console
{
    using System;
    using System.Globalization;
    using System.IO;
    using Waffle.Cli.Commands;
    using Waffle.Packs;

    /// <summary>
    /// Writes one line for each finished trial of the packs step. Thread safe.
    /// </summary>
    public sealed class PackStepPrinter : IProgress<TaskResult>
    {
        private readonly TextWriter _Writer;
        private readonly object _Lock = new object();

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="writer">Writer (stderr). Not null.</param>
        /// <exception cref="ArgumentNullException">writer is null.</exception>
        public PackStepPrinter(TextWriter writer)
        {
            ArgumentNullException.ThrowIfNull(writer);
            _Writer = writer;
        }

        /// <inheritdoc />
        public void Report(TaskResult value)
        {
            ArgumentNullException.ThrowIfNull(value);
            lock (_Lock)
            {
                _Writer.WriteLine("pack " + CliText.Printable(value.Pack + "/" + value.Task) + " trial " + (value.Trial + 1L).ToString(CultureInfo.InvariantCulture) + ": " + PackResultText.Outcome(value.Outcome));
                _Writer.Flush();
            }
        }
    }
}
