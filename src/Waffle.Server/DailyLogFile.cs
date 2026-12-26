namespace Waffle.Server
{
    using System;
    using System.Globalization;
    using System.IO;
    using System.Threading;
    using SyslogLogging;
    using Waffle.Server.Core;

    /// <summary>
    /// Gives the log one file for each day in UTC, like the times inside, and deletes old ones. The log module itself names its
    /// files by local time. A line that is written while the day changes may still be in the file of the day before. Thread safe.
    /// </summary>
    public sealed class DailyLogFile : IDisposable
    {
        private const string _Format = "yyyyMMdd";
        private readonly LoggingModule _Logging;
        private readonly string _Path;
        private readonly int _RetentionDays;
        private readonly TimeProvider _Clock;
        private readonly object _Lock = new object();
        private readonly ITimer _Timer;
        private DateTime _Day = DateTime.MinValue;
        private bool _Disposed = false;

        /// <summary>
        /// Start writing files.
        /// </summary>
        /// <param name="logging">Log.</param>
        /// <param name="path">File. The date is added to its name.</param>
        /// <param name="retentionDays">Days to keep files. Minimum 1, maximum 3650.</param>
        /// <param name="clock">Clock, or null for the one of the system.</param>
        public DailyLogFile(LoggingModule logging, string path, int retentionDays, TimeProvider? clock = null)
        {
            _Logging = Require.NotNull(logging, nameof(logging));
            _Path = Path.GetFullPath(Require.NotBlank(path, nameof(path)));
            _RetentionDays = Require.Range(retentionDays, 1, 3650, nameof(retentionDays));
            _Clock = clock ?? TimeProvider.System;
            Update();
            _Logging.Settings.FileLogging = FileLoggingMode.SingleLogFile;
            _Timer = _Clock.CreateTimer(state => Update(), null, Wait(), Timeout.InfiniteTimeSpan);
        }

        /// <summary>
        /// File of a day.
        /// </summary>
        /// <param name="day">Time in UTC. Any value is valid.</param>
        /// <returns>Path.</returns>
        public string FileOf(DateTime day)
        {
            return _Path + "." + day.ToString(_Format, CultureInfo.InvariantCulture);
        }

        /// <inheritdoc />
        public void Dispose()
        {
            lock (_Lock)
            {
                if (_Disposed) return;
                _Disposed = true;
            }
            _Timer.Dispose();
        }

        private void Update()
        {
            lock (_Lock)
            {
                if (_Disposed) return;
                DateTime today = _Clock.GetUtcNow().UtcDateTime.Date;
                if (today != _Day)
                {
                    _Logging.Settings.LogFilename = FileOf(today);
                    _Day = today;
                    Clean(today);
                }
                // The first call comes from the constructor, before there is a timer.
                _Timer?.Change(Wait(), Timeout.InfiniteTimeSpan);
            }
        }

        private TimeSpan Wait()
        {
            // Not longer than a minute, because a computer that sleeps or changes its clock does not count the time.
            DateTime now = _Clock.GetUtcNow().UtcDateTime;
            TimeSpan left = now.Date.AddDays(1) - now;
            return left < TimeSpan.FromMinutes(1) ? left : TimeSpan.FromMinutes(1);
        }

        private void Clean(DateTime today)
        {
            string start = Path.GetFileName(_Path) + ".";
            try
            {
                foreach (string file in Directory.GetFiles(Path.GetDirectoryName(_Path)!))
                {
                    string name = Path.GetFileName(file);
                    if (!name.StartsWith(start, StringComparison.Ordinal) || !DateTime.TryParseExact(name.AsSpan(start.Length), _Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime day)) continue;
                    if (day < today.AddDays(-_RetentionDays)) File.Delete(file);
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // The log is no reason to stop, and the next day tries again.
                _Logging.Warn("[Log] old log files could not be deleted: " + e.Message);
            }
        }
    }
}
