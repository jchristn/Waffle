namespace Waffle.Cli.Console
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.IO;

    /// <summary>
    /// Writes run progress to stderr: a single updating line for the dimension in progress when stderr is a terminal,
    /// and plain lines (one per finished dimension) when it is redirected. Thread safe.
    /// </summary>
    public class ProgressPrinter : IProgress<EvaluationProgress>
    {
        private readonly TextWriter _Writer;
        private readonly bool _Terminal;
        private readonly ConsoleStyle _Style;
        private readonly object _Lock = new object();
        private readonly HashSet<string> _Finished = new HashSet<string>(StringComparer.Ordinal);
        private readonly Stopwatch _Throttle = Stopwatch.StartNew();
        private bool _LineOpen = false;
        private EvaluationPhaseEnum _LastPhase = EvaluationPhaseEnum.Planning;
        private bool _AnnouncedRunning = false;
        private readonly Stopwatch _Periodic = Stopwatch.StartNew();
        private readonly Stopwatch _Elapsed = Stopwatch.StartNew();
        private readonly long _PeriodMs;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="writer">Stderr writer. Not null.</param>
        /// <param name="terminal">True when stderr is a terminal.</param>
        /// <param name="style">Styles.</param>
        public ProgressPrinter(TextWriter writer, bool terminal, ConsoleStyle style)
            : this(writer, terminal, style, 30000)
        {
        }

        /// <summary>
        /// Instantiate with a custom period for the plain progress lines written when the writer is not a terminal.
        /// </summary>
        /// <param name="writer">Writer (stderr).</param>
        /// <param name="terminal">True when the writer is an interactive terminal.</param>
        /// <param name="style">Console style.</param>
        /// <param name="periodMs">Milliseconds between plain progress lines when not a terminal; 0 writes one per update.</param>
        public ProgressPrinter(TextWriter writer, bool terminal, ConsoleStyle style, long periodMs)
        {
            ArgumentNullException.ThrowIfNull(writer);
            ArgumentNullException.ThrowIfNull(style);
            _Writer = writer;
            _Terminal = terminal;
            _Style = style;
            _PeriodMs = Math.Max(0, periodMs);
        }

        /// <inheritdoc />
        public void Report(EvaluationProgress value)
        {
            ArgumentNullException.ThrowIfNull(value);
            lock (_Lock)
            {
                if (value.Phase == EvaluationPhaseEnum.Running && !_AnnouncedRunning)
                {
                    _AnnouncedRunning = true;
                    _Writer.WriteLine("Running " + Count(value.TotalTrials, "trial") + " across " + Count(value.Dimensions.Count, "dimension") + ".");
                    _Writer.WriteLine("Progress lines show each dimension's score so far, computed as in the final table (calibration shows the plain trial mean until the end).");
                    _Periodic.Restart();
                }

                DimensionProgress? active = null;
                foreach (DimensionProgress d in value.Dimensions)
                {
                    if (d.TotalTrials > 0 && d.CompletedTrials >= d.TotalTrials && !_Finished.Contains(d.Dimension))
                    {
                        _Finished.Add(d.Dimension);
                        CloseLine();
                        _Writer.WriteLine(Line(d, true));
                    }
                    else if (d.CompletedTrials > 0 && d.CompletedTrials < d.TotalTrials)
                    {
                        active = d;
                    }
                }

                if (!_Terminal && value.Phase == EvaluationPhaseEnum.Running && _Periodic.ElapsedMilliseconds >= _PeriodMs
                    && value.CompletedTrials < value.TotalTrials)
                {
                    _Periodic.Restart();
                    _Writer.WriteLine("progress " + value.CompletedTrials.ToString(CultureInfo.InvariantCulture) + "/" + value.TotalTrials.ToString(CultureInfo.InvariantCulture)
                        + " trials, " + Count(value.Errors, "error") + ", " + Elapsed(_Elapsed.Elapsed) + " elapsed");
                }

                if (_Terminal && active != null && (_Throttle.ElapsedMilliseconds > 100 || !_LineOpen))
                {
                    _Throttle.Restart();
                    _Writer.Write("\r" + Line(active, false) + "\u001b[K");
                    _LineOpen = true;
                }

                if (value.Phase != _LastPhase)
                {
                    _LastPhase = value.Phase;
                    if (value.Phase == EvaluationPhaseEnum.Scoring)
                    {
                        CloseLine();
                        _Writer.WriteLine("Scoring.");
                    }
                }
                _Writer.Flush();
            }
        }

        /// <summary>
        /// End any open updating line.
        /// </summary>
        public void Finish()
        {
            lock (_Lock)
            {
                CloseLine();
                _Writer.Flush();
            }
        }

        private void CloseLine()
        {
            if (_LineOpen)
            {
                _Writer.Write("\r\u001b[K");
                _LineOpen = false;
            }
        }

        private string Line(DimensionProgress d, bool done)
        {
            double? live = d.Score ?? (d.GradedTrials > 0 ? d.ScoreSum / d.GradedTrials : (double?)null);
            string mean = live != null ? live.Value.ToString("0.00", CultureInfo.InvariantCulture) : "-";
            string errors = d.Errors > 0 ? _Style.Red(", " + Count(d.Errors, "error")) : "";
            string head = done ? _Style.Green("done") : _Style.Yellow("....");
            return head + " " + d.Dimension.PadRight(14) + " " + d.CompletedTrials.ToString(CultureInfo.InvariantCulture) + "/" + d.TotalTrials.ToString(CultureInfo.InvariantCulture)
                + " trials  score so far " + mean + errors;
        }

        /// <summary>
        /// A count with its noun, singular or plural.
        /// </summary>
        /// <param name="n">Count.</param>
        /// <param name="noun">Singular noun.</param>
        /// <returns>Text such as "1 trial" or "3 trials".</returns>
        public static string Count(int n, string noun)
        {
            CliGuard.NotNull(noun, nameof(noun));
            return n.ToString(CultureInfo.InvariantCulture) + " " + noun + (n == 1 ? "" : "s");
        }

        private static string Elapsed(TimeSpan t)
        {
            if (t.TotalMinutes < 1) return ((int)t.TotalSeconds).ToString(CultureInfo.InvariantCulture) + "s";
            return ((int)t.TotalMinutes).ToString(CultureInfo.InvariantCulture) + "m" + t.Seconds.ToString("00", CultureInfo.InvariantCulture) + "s";
        }
    }
}
