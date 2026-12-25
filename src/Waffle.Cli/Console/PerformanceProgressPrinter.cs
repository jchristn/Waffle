namespace Waffle.Cli.Console
{
    using System;
    using System.Globalization;
    using System.IO;
    using Waffle.Performance;

    /// <summary>
    /// Prints a line when a workload starts to report and for each failed attempt. Thread safe.
    /// </summary>
    public class PerformanceProgressPrinter : IProgress<PerformanceProgress>
    {
        private readonly TextWriter _Writer;
        private readonly object _Lock = new object();
        private string _Workload = "";

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="writer">Where to print. Not null.</param>
        public PerformanceProgressPrinter(TextWriter writer)
        {
            ArgumentNullException.ThrowIfNull(writer);
            _Writer = writer;
        }

        /// <inheritdoc />
        public void Report(PerformanceProgress value)
        {
            ArgumentNullException.ThrowIfNull(value);
            lock (_Lock)
            {
                if (value.Workload != _Workload)
                {
                    _Workload = value.Workload;
                    _Writer.WriteLine("[" + value.Completed.ToString(CultureInfo.InvariantCulture) + "/" + value.Planned.ToString(CultureInfo.InvariantCulture) + "] " + value.Workload);
                }
                if (value.Sample != null && !value.Sample.Succeeded) _Writer.WriteLine("  " + (value.Sample.Retried ? "Retrying after: " : "Failed: ") + value.Sample.Error);
            }
        }
    }
}
