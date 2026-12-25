namespace Test.Shared.Server.Support
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Npgsql;

    /// <summary>
    /// A PostgreSQL container with a unique name on a free port. It starts with the first suite that needs it and is
    /// removed after the last. It also ends by itself after 30 minutes, in case the test process is killed.
    /// </summary>
    public static class PostgresContainer
    {
        private static readonly string[] _Images = new string[] { "postgres:17-alpine", "postgres:16-alpine", "postgres:17", "postgres:16" };
        private static readonly SemaphoreSlim _Lock = new SemaphoreSlim(1, 1);
        private static readonly string? _External = Environment.GetEnvironmentVariable("WAFFLE_TEST_POSTGRES");
        private static readonly Lazy<string?> _Image = new Lazy<string?>(FindImage);
        private static string? _Name = null;
        private static string? _Admin = null;
        private static int _Users = 0;

        /// <summary>
        /// Why PostgreSQL tests cannot run here, or null when they can.
        /// </summary>
        public static string? SkipReason
        {
            get
            {
                if (!String.IsNullOrEmpty(_External) || _Image.Value != null) return null;
                return "needs Docker with a postgres image, or a connection string in WAFFLE_TEST_POSTGRES";
            }
        }

        /// <summary>
        /// Start the container when needed and create an empty database.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Connection string.</returns>
        public static async Task<string> AcquireAsync(CancellationToken token)
        {
            await _Lock.WaitAsync(token).ConfigureAwait(false);
            try
            {
                if (_Admin == null) _Admin = String.IsNullOrEmpty(_External) ? await StartAsync(token).ConfigureAwait(false) : _External;
                _Users++;
                string name = "waffle_test_" + Guid.NewGuid().ToString("N");
                using NpgsqlConnection connection = new NpgsqlConnection(_Admin);
                await connection.OpenAsync(token).ConfigureAwait(false);
                using NpgsqlCommand command = new NpgsqlCommand("CREATE DATABASE " + name, connection);
                await command.ExecuteNonQueryAsync(token).ConfigureAwait(false);
                return new NpgsqlConnectionStringBuilder(_Admin) { Database = name, MaxPoolSize = 20 }.ToString();
            }
            finally
            {
                _Lock.Release();
            }
        }

        /// <summary>
        /// Drop a database made by <see cref="AcquireAsync"/>, and remove the container after its last user.
        /// </summary>
        /// <param name="connectionString">Connection string from <see cref="AcquireAsync"/>.</param>
        /// <returns>Task.</returns>
        public static async Task ReleaseAsync(string connectionString)
        {
            ArgumentNullException.ThrowIfNull(connectionString);
            await _Lock.WaitAsync().ConfigureAwait(false);
            try
            {
                _Users--;
                NpgsqlConnection.ClearAllPools();
                if (_Name != null && _Users < 1)
                {
                    Docker(60000, "rm", "-f", _Name);
                    _Name = null;
                    _Admin = null;
                    return;
                }
                using NpgsqlConnection connection = new NpgsqlConnection(_Admin);
                await connection.OpenAsync().ConfigureAwait(false);
                using NpgsqlCommand command = new NpgsqlCommand("DROP DATABASE IF EXISTS " + new NpgsqlConnectionStringBuilder(connectionString).Database + " WITH (FORCE)", connection);
                await command.ExecuteNonQueryAsync().ConfigureAwait(false);
            }
            finally
            {
                _Lock.Release();
            }
        }

        private static async Task<string> StartAsync(CancellationToken token)
        {
            string name = "waffle-test-pg-" + Guid.NewGuid().ToString("N").Substring(0, 12);
            string password = Guid.NewGuid().ToString("N");
            string? id = Docker(120000, "run", "-d", "--rm", "--name", name, "-e", "POSTGRES_PASSWORD=" + password, "-p", "127.0.0.1::5432", _Image.Value!,
                "timeout", "1800", "docker-entrypoint.sh", "postgres", "-c", "fsync=off", "-c", "max_connections=200");
            if (id == null) throw new InvalidOperationException("The PostgreSQL container did not start.");
            _Name = name;
            AppDomain.CurrentDomain.ProcessExit += (sender, e) => { if (_Name != null) Docker(60000, "rm", "-f", _Name); };
            string port = (Docker(30000, "port", name, "5432/tcp") ?? "").Split('\n')[0].Split(':').Last().Trim();
            string ret = "Host=127.0.0.1;Port=" + port + ";Username=postgres;Password=" + password + ";Database=postgres;Timeout=5";
            Stopwatch watch = Stopwatch.StartNew();
            while (true)
            {
                try
                {
                    using NpgsqlConnection connection = new NpgsqlConnection(ret + ";Pooling=false");
                    await connection.OpenAsync(token).ConfigureAwait(false);
                    return ret;
                }
                catch (NpgsqlException) when (watch.Elapsed < TimeSpan.FromSeconds(60))
                {
                    await Task.Delay(200, token).ConfigureAwait(false);
                }
            }
        }

        private static string? FindImage()
        {
            string? images = Docker(120000, "images", "--format", "{{.Repository}}:{{.Tag}}");
            return images == null ? null : _Images.FirstOrDefault(i => images.Split('\n').Any(l => l.Trim() == i));
        }

        private static string? Docker(int timeoutMs, params string[] arguments)
        {
            try
            {
                ProcessStartInfo start = new ProcessStartInfo("docker") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
                foreach (string argument in arguments) start.ArgumentList.Add(argument);
                using Process process = Process.Start(start)!;
                Task<string> output = process.StandardOutput.ReadToEndAsync();
                Task<string> error = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(timeoutMs))
                {
                    process.Kill(true);
                    return null;
                }
                Task.WaitAll(new List<Task> { output, error });
                return process.ExitCode == 0 ? output.Result.Trim() : null;
            }
            catch (System.ComponentModel.Win32Exception)
            {
                return null;
            }
        }
    }
}
