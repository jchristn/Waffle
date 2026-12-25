namespace Waffle.Server.Telemetry
{
    using System;
    using System.Collections.Generic;
    using Microsoft.Extensions.Logging;
    using SyslogLogging;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Security;

    /// <summary>
    /// Sends what the server logs to OpenTelemetry as well. The exporter has a bounded queue of its own, so logging never waits
    /// for the network. A line written while a request is handled carries the ids of its trace.
    /// </summary>
    internal sealed class LogForwarder : IDisposable
    {
        /// <summary>
        /// Longest message sent. The rest is cut.
        /// </summary>
        internal const int MaxLength = 16384;

        private readonly LoggingModule _Logging;
        private readonly ILogger _Target;

        internal LogForwarder(LoggingModule logging, ILogger target)
        {
            _Logging = Require.NotNull(logging, nameof(logging));
            _Target = Require.NotNull(target, nameof(target));
            _Logging.MessageLogged += Forward;
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _Logging.MessageLogged -= Forward;
        }

        /// <summary>
        /// The part of the server a line names at its start, for example <c>Runs</c> in <c>[Runs] started</c>.
        /// </summary>
        /// <param name="message">Line.</param>
        /// <returns>Name, or <c>Server</c> when the line names none.</returns>
        internal static string Component(string message)
        {
            Require.NotNull(message, nameof(message));
            int end = message.IndexOf(']', StringComparison.Ordinal);
            return message.StartsWith('[') && end > 1 && end < 32 ? message.Substring(1, end - 1) : "Server";
        }

        private static LogLevel Level(Severity severity)
        {
            return severity == Severity.Debug ? LogLevel.Debug : severity == Severity.Info ? LogLevel.Information : severity == Severity.Warn ? LogLevel.Warning : severity == Severity.Error ? LogLevel.Error : LogLevel.Critical;
        }

        private void Forward(LogEntry entry)
        {
            string message = Redactor.Text(entry.Message ?? "");
            if (message.Length > MaxLength) message = message.Substring(0, MaxLength) + " [cut]";
            List<KeyValuePair<string, object?>> state = new List<KeyValuePair<string, object?>> { new KeyValuePair<string, object?>("component", Component(message)) };
            _Target.Log(Level(entry.Severity), default, state, null, (s, e) => message);
        }
    }
}
