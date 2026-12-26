namespace Waffle.Runner.Logging
{
    using System;
    using System.Globalization;
    using System.IO;
    using System.Text;
    using Waffle.Runner.Protocol;
    using Waffle.Runner.Security;

    /// <summary>
    /// Writes log lines to a file that only its owner can read. At the size limit the file is renamed to end in .1, replacing
    /// the one before. Thread safe.
    /// </summary>
    public class RunnerFileLog : IRunnerLog
    {
        private readonly object _Lock = new object();
        private readonly string _Path;
        private readonly long _MaxBytes;
        private readonly RunnerLogLevelEnum _Lowest;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="path">File. Not empty. Its folder must exist.</param>
        /// <param name="lowest">Lowest level that is written. Default Info.</param>
        /// <param name="maxBytes">Size limit. Default 10 MiB, minimum 1024.</param>
        /// <exception cref="ArgumentException">An argument is not valid.</exception>
        public RunnerFileLog(string path, RunnerLogLevelEnum lowest = RunnerLogLevelEnum.Info, long maxBytes = 10 * 1024 * 1024)
        {
            _Path = RunnerGuard.Text(path, 4096, nameof(path));
            _Lowest = RunnerGuard.Defined(lowest, nameof(lowest));
            _MaxBytes = RunnerGuard.Range(maxBytes, 1024, Int64.MaxValue, nameof(maxBytes));
        }

        /// <inheritdoc />
        public void Write(RunnerLogLevelEnum level, string message)
        {
            ArgumentNullException.ThrowIfNull(message);
            RunnerGuard.Defined(level, nameof(level));
            if (level < _Lowest) return;
            byte[] line = Encoding.UTF8.GetBytes(Format(DateTime.UtcNow, level, message));
            lock (_Lock)
            {
                try
                {
                    FileInfo info = new FileInfo(_Path);
                    if (info.Exists && info.Length + line.Length > _MaxBytes) File.Move(_Path, _Path + ".1", true);
                    using (FileStream stream = RunnerFiles.Create(_Path, FileMode.Append)) stream.Write(line, 0, line.Length);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    // A full disk must not stop runs. There is nowhere left to report it.
                }
            }
        }

        /// <summary>
        /// Make one line. Line breaks in the message become spaces, so a message cannot imitate another line.
        /// </summary>
        /// <param name="atUtc">Time, in UTC. Any value is valid.</param>
        /// <param name="level">Level.</param>
        /// <param name="message">Message, or null.</param>
        /// <returns>Line with its line break.</returns>
        public static string Format(DateTime atUtc, RunnerLogLevelEnum level, string? message)
        {
            RunnerGuard.Defined(level, nameof(level));
            StringBuilder text = new StringBuilder(message ?? "");
            for (int i = 0; i < text.Length; i++) if (Char.IsControl(text[i])) text[i] = ' ';
            return atUtc.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture) + " " + level.ToString().ToUpperInvariant().PadRight(7) + " " + text + "\n";
        }
    }
}
