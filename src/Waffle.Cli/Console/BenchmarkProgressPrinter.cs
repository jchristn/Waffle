namespace Waffle.Cli.Console
{
    using System;
    using System.IO;
    using Waffle.Benchmarks;

    /// <summary>
    /// Writes a line of progress for each retry and for every tenth item. Thread safe when the writer is.
    /// </summary>
    public sealed class BenchmarkProgressPrinter : IProgress<BenchmarkProgress>
    {
        private const int _Every = 10;
        private readonly TextWriter _Writer;

        /// <summary>
        /// Instantiate the printer.
        /// </summary>
        /// <param name="writer">Where lines go. Not null.</param>
        public BenchmarkProgressPrinter(TextWriter writer)
        {
            ArgumentNullException.ThrowIfNull(writer);
            _Writer = writer;
        }

        /// <inheritdoc />
        public void Report(BenchmarkProgress value)
        {
            ArgumentNullException.ThrowIfNull(value);
            if (value.Message != null || value.Done % _Every == 0 || value.Done == value.Total) _Writer.WriteLine(BenchmarkText.Progress(value));
        }
    }
}
