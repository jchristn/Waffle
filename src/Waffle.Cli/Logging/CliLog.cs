namespace Waffle.Cli.Logging
{
    using System;
    using System.Collections.Generic;
    using SyslogLogging;

    /// <summary>
    /// Optional debug log written through SyslogLogging to a file. Every message is scrubbed of known secret values
    /// before it is written. Thread safe.
    /// </summary>
    public class CliLog : IDisposable
    {
        private readonly LoggingModule? _Logger;
        private readonly List<string> _Secrets = new List<string>();
        private readonly object _Lock = new object();

        /// <summary>
        /// Instantiate. A null path disables logging.
        /// </summary>
        /// <param name="path">Log file path or null.</param>
        public CliLog(string? path)
        {
            if (!String.IsNullOrEmpty(path))
            {
                _Logger = new LoggingModule(path, FileLoggingMode.SingleLogFile, false);
            }
        }

        /// <summary>
        /// Add secret values to scrub.
        /// </summary>
        /// <param name="secrets">Secrets.</param>
        public void AddSecrets(IEnumerable<string>? secrets)
        {
            if (secrets == null) return;
            lock (_Lock)
            {
                foreach (string s in secrets)
                {
                    if (!String.IsNullOrEmpty(s) && !_Secrets.Contains(s)) _Secrets.Add(s);
                }
            }
        }

        /// <summary>
        /// Write a debug message.
        /// </summary>
        /// <param name="message">Message.</param>
        public void Debug(string message)
        {
            CliGuard.NotNull(message, nameof(message));
            if (_Logger == null) return;
            _Logger.Debug(Scrub(message));
        }

        /// <summary>
        /// Write a warning.
        /// </summary>
        /// <param name="message">Message.</param>
        public void Warn(string message)
        {
            CliGuard.NotNull(message, nameof(message));
            if (_Logger == null) return;
            _Logger.Warn(Scrub(message));
        }

        /// <summary>
        /// Write an error.
        /// </summary>
        /// <param name="message">Message.</param>
        public void Error(string message)
        {
            CliGuard.NotNull(message, nameof(message));
            if (_Logger == null) return;
            _Logger.Error(Scrub(message));
        }

        /// <inheritdoc />
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Dispose pattern.
        /// </summary>
        /// <param name="disposing">True when disposing.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (disposing && _Logger != null) _Logger.Dispose();
        }

        private string Scrub(string message)
        {
            string s = message ?? "";
            lock (_Lock)
            {
                foreach (string secret in _Secrets) s = s.Replace(secret, "***", StringComparison.Ordinal);
            }
            return s;
        }
    }
}
