namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using Waffle.Telemetry;

    /// <summary>
    /// Counts the records of a trace as TraceReader.ReadAsync gives them, from the lines as they were written. Work that has
    /// children has two lines, one when it began and one when it ended, and is one record. Not thread safe.
    /// </summary>
    public sealed class TraceCounter
    {
        private readonly HashSet<string> _Open = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _Runs = new HashSet<string>(StringComparer.Ordinal);
        private long _Ended = 0;

        /// <summary>
        /// Lines. Minimum 0.
        /// </summary>
        public long Lines { get; private set; } = 0;

        /// <summary>
        /// Records. Minimum 0.
        /// </summary>
        public long Records
        {
            get { return _Ended + _Open.Count + _Runs.Count; }
        }

        /// <summary>
        /// Count a line.
        /// </summary>
        /// <param name="record">Record of the line. Not null.</param>
        /// <exception cref="ArgumentNullException">record is null.</exception>
        public void Add(TelemetryRecord record)
        {
            ArgumentNullException.ThrowIfNull(record);
            Lines++;
            if (record is RunTelemetry) _Runs.Add(record.Id);
            else if (record.Status == TelemetryStatusEnum.Running) _Open.Add(record.Id);
            else
            {
                _Open.Remove(record.Id);
                _Ended++;
            }
        }

        /// <summary>
        /// The counts as text.
        /// </summary>
        /// <returns>Text such as "128 records in 169 lines".</returns>
        public string Describe()
        {
            return Records.ToString(System.Globalization.CultureInfo.InvariantCulture) + " records" + (Lines == Records ? "" : " in " + Lines.ToString(System.Globalization.CultureInfo.InvariantCulture) + " lines");
        }
    }
}
