namespace Waffle.Server
{
    using System;
    using System.Collections.Generic;
    using System.Data.Common;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Sockets;
    using System.Threading;
    using System.Threading.Tasks;
    using Npgsql;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Security;
    using Waffle.Server.Core.Settings;

    /// <summary>
    /// Checks that a server can start with its settings. It runs before a start, and before changed settings are saved, so
    /// that nobody locks themselves out with a value the server cannot start with. It leaves nothing behind. Each problem
    /// names the setting, its value unless it is secret, and what to do. Thread safe (stateless).
    /// </summary>
    public static class StartChecks
    {
        /// <summary>
        /// Check settings.
        /// </summary>
        /// <param name="settings">Combined settings, with those of the environment.</param>
        /// <param name="changed">Names of the settings that change, which limits the checks to what they affect. Null checks everything.</param>
        /// <param name="runningPort">Port the calling server listens on, which is not free but will be. 0 when none does. 0 to 65535.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="ServerException"><c>validationFailed</c> with every setting that prevents a start.</exception>
        public static async Task CheckAsync(ServerSettings settings, IReadOnlyCollection<string>? changed = null, int runningPort = 0, CancellationToken token = default)
        {
            Require.NotNull(settings, nameof(settings));
            Require.Range(runningPort, 0, 65535, nameof(runningPort));
            List<FieldException> problems = new List<FieldException>();
            void Add(FieldException? problem)
            {
                if (problem != null) problems.Add(problem);
            }
            bool Has(string prefix)
            {
                return changed == null || changed.Any(n => n.StartsWith(prefix, StringComparison.Ordinal));
            }

            FieldException? key = Key(settings, changed);
            Add(key);
            if (key == null && (Has("rest.hostname") || Has("rest.port"))) Add(await AddressAsync(settings.Rest, runningPort, token).ConfigureAwait(false));
            if (Has("content.directory")) Add(Folder("content.directory", settings.Content.Directory, settings.Content.Directory));
            if (Has("logging.filename") && settings.Logging.Filename != null) Add(WritableFile("logging.filename", settings.Logging.Filename));
            if (Has("logging.syslogHost") && settings.Logging.SyslogHost != null) Add(await SyslogAsync(settings.Logging.SyslogHost, token).ConfigureAwait(false));
            if (Has("database.")) Add(await DatabaseAsync(settings.Database, token).ConfigureAwait(false));
            if (problems.Count < 1) return;
            ServerException ret = new ServerException(ErrorCodes.ValidationFailed, String.Join(" ", problems.Select(p => p.Message)));
            foreach (FieldException problem in problems) ret.Field(problem.Field, problem.Code, problem.Message);
            throw ret;
        }

        /// <summary>
        /// Explain why the server cannot listen.
        /// </summary>
        /// <param name="rest">Settings of the address.</param>
        /// <param name="exception">What the system said.</param>
        /// <returns>Problem.</returns>
        internal static FieldException Listen(RestSettings rest, Exception exception)
        {
            Require.NotNull(rest, nameof(rest));
            Require.NotNull(exception, nameof(exception));
            string port = rest.Port.ToString(CultureInfo.InvariantCulture);
            string start = "The server cannot listen on " + rest.Hostname + " port " + port + ", which `rest.hostname` and `rest.port` set: " + Reason(exception) + ". ";
            SocketError error = (exception as SocketException)?.SocketErrorCode ?? SocketError.SocketError;
            if (error == SocketError.AddressAlreadyInUse) return Problem("rest.port", start + "Stop the program that uses the port, or choose another one. 0 picks a free port.");
            if (error == SocketError.AccessDenied) return Problem("rest.port", start + "Choose a port above 1023, or give the server the right to use this one.");
            return Problem("rest.hostname", start + "Set `rest.hostname` to an address of this computer, such as 127.0.0.1, or 0.0.0.0 for all of them.");
        }

        /// <summary>
        /// Explain why a database cannot be used.
        /// </summary>
        /// <param name="database">Settings of the database.</param>
        /// <param name="exception">What the database said.</param>
        /// <returns>Problem.</returns>
        internal static FieldException Database(DatabaseSettings database, Exception exception)
        {
            Require.NotNull(database, nameof(database));
            Require.NotNull(exception, nameof(exception));
            if (database.Type == "sqlite") return Problem("database.filename", "The server cannot use the database file " + Path.GetFullPath(database.Filename) + ", which `database.filename` sets: " + Reason(exception) + ". Choose a file that this server may write, or one that does not exist yet.");
            NpgsqlException? driver = Chain(exception).OfType<NpgsqlException>().FirstOrDefault();
            string state = (driver as PostgresException)?.SqlState ?? "";
            string start = "The server cannot use the PostgreSQL database " + database.Name + " at " + database.Hostname + " port " + database.Port.ToString(CultureInfo.InvariantCulture) + " as user " + (database.Username ?? "(none)") + ": " + Reason(exception) + ". ";
            if (state == "3D000") return Problem("database.name", start + "Create the database, or correct `database.name`.");
            if (state == "28P01") return Problem("database.password", start + "Correct `database.username` or `database.password`.");
            if (state.StartsWith("28", StringComparison.Ordinal) || state == "42501" || (driver == null && exception is InvalidOperationException && exception is not ServerException)) return Problem("database.username", start + "Correct `database.username`, or change what the user may do.");
            if (driver != null && driver is not PostgresException && driver.Message.Contains("SSL", StringComparison.Ordinal)) return Problem("database.requireEncryption", start + "Turn on TLS in PostgreSQL, or set `database.requireEncryption` to false.");
            return Problem("database.hostname", start + "Start PostgreSQL, or correct `database.hostname` and `database.port`.");
        }

        private static FieldException? Key(ServerSettings settings, IReadOnlyCollection<string>? changed)
        {
            string? problem = WaffleServer.KeyProblem(settings.Rest.Hostname, new SecretProtector(settings.Security.MasterKey, settings.Security.PreviousMasterKey).UsesDevelopmentKey);
            if (problem == null) return null;
            // The field is the one that somebody changed.
            bool byKey = changed != null && changed.Contains("security.masterKey") && !changed.Contains("rest.hostname");
            return Problem(byKey ? "security.masterKey" : "rest.hostname", problem);
        }

        private static async Task<FieldException?> AddressAsync(RestSettings rest, int runningPort, CancellationToken token)
        {
            try
            {
                IPAddress address = rest.Hostname == "*" || rest.Hostname == "+" ? IPAddress.Any : IPAddress.TryParse(rest.Hostname, out IPAddress? given) ? given : (await Dns.GetHostAddressesAsync(rest.Hostname, token).ConfigureAwait(false)).FirstOrDefault() ?? throw new SocketException((int)SocketError.HostNotFound);
                using TcpListener listener = new TcpListener(address, rest.Port == runningPort ? 0 : rest.Port);
                listener.Start();
                return null;
            }
            catch (Exception e) when (e is SocketException || e is ArgumentException)
            {
                return Listen(rest, e);
            }
        }

        private static async Task<FieldException?> SyslogAsync(string host, CancellationToken token)
        {
            try
            {
                await Dns.GetHostAddressesAsync(host, token).ConfigureAwait(false);
                return null;
            }
            catch (Exception e) when (e is SocketException || e is ArgumentException)
            {
                return Problem("logging.syslogHost", "The syslog server " + host + ", which `logging.syslogHost` sets, has no address: " + Reason(e) + ". Correct the name, or leave it empty to send nothing.");
            }
        }

        private static async Task<FieldException?> DatabaseAsync(DatabaseSettings settings, CancellationToken token)
        {
            bool sqlite = settings.Type == "sqlite";
            if (sqlite)
            {
                FieldException? file = WritableFile("database.filename", settings.Filename);
                if (file != null || !File.Exists(settings.Filename)) return file;
            }
            try
            {
                IDatabase database = Create(settings);
                await using (database.ConfigureAwait(false)) await database.CheckAsync(token).ConfigureAwait(false);
                return null;
            }
            catch (Exception e) when (e is ServerException || e is InvalidOperationException || e is DbException || e is IOException || e is ArgumentException)
            {
                return Database(settings, e);
            }
        }

        /// <summary>
        /// Create the driver that settings name.
        /// </summary>
        /// <param name="settings">Settings.</param>
        /// <returns>Database. The caller disposes it.</returns>
        internal static IDatabase Create(DatabaseSettings settings)
        {
            Require.NotNull(settings, nameof(settings));
            return settings.Type == "postgresql" ? DatabaseFactory.Postgresql(ConnectionStrings.Postgresql(settings)) : DatabaseFactory.Sqlite(settings.Filename);
        }

        private static FieldException? WritableFile(string setting, string path)
        {
            try
            {
                string full = Path.GetFullPath(path);
                if (Directory.Exists(full)) return Problem(setting, "`" + setting + "` is " + full + ", which is a folder. Add a file name.");
                if (File.Exists(full)) using (new FileStream(full, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete)) return null;
                return Folder(setting, Path.GetDirectoryName(full)!, full);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
            {
                return Problem(setting, "The server cannot write the file " + path + ", which `" + setting + "` sets: " + Reason(e) + ". Choose a file that this server may write.");
            }
        }

        private static FieldException? Folder(string setting, string folder, string value)
        {
            string attempt = "";
            try
            {
                string existing = Path.GetFullPath(folder);
                while (!Directory.Exists(existing))
                {
                    if (File.Exists(existing)) return Problem(setting, "`" + setting + "` is " + value + ", but " + existing + " is a file and not a folder. Choose another place.");
                    existing = Path.GetDirectoryName(existing) ?? throw new DirectoryNotFoundException("the folder does not exist");
                }
                // Only a try tells whether the file system takes a new file or folder.
                attempt = Path.Combine(existing, ".waffle-check-" + Guid.NewGuid().ToString("N"));
                using (new FileStream(attempt, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose)) return null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
            {
                return Problem(setting, "The server cannot write to " + value + ", which `" + setting + "` sets: " + Reason(e).Replace(" : '" + attempt + "'", "", StringComparison.Ordinal) + ". Choose a place that this server may write to, or change its permissions.");
            }
        }

        private static FieldException Problem(string setting, string message)
        {
            return new FieldException(setting, "invalid", message);
        }

        private static IEnumerable<Exception> Chain(Exception exception)
        {
            for (Exception? e = exception; e != null; e = e.InnerException) yield return e;
        }

        private static string Reason(Exception exception)
        {
            // The innermost exception knows the cause, such as a refused connection.
            Exception cause = Chain(exception).Last();
            string text = cause is PostgresException e ? e.MessageText : cause.Message;
            return text.ReplaceLineEndings(" ").Trim().TrimEnd('.');
        }
    }
}
