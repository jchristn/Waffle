namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading.Tasks;
    using Waffle.Cli.Arguments;
    using Waffle.Cli.Console;
    using Waffle.Exceptions;
    using Waffle.Telemetry;

    /// <summary>
    /// The trace file that run, resume, perf and pack run write with --trace. Thread safe (stateless).
    /// </summary>
    public static class TraceFiles
    {
        /// <summary>
        /// What a trace names as the program that ran it.
        /// </summary>
        public const string Executor = "cli";

        /// <summary>
        /// Check the trace options and open nothing.
        /// </summary>
        /// <param name="env">Environment. Not null.</param>
        /// <param name="a">Parsed arguments. Not null.</param>
        /// <returns>Full path of the trace, or null when none was asked for.</returns>
        /// <exception cref="CliUsageException">--trace has no file or names the file of another option, or a trace option is given without it.</exception>
        public static string? FilePath(CliEnvironment env, ParsedArguments a)
        {
            ArgumentNullException.ThrowIfNull(env);
            ArgumentNullException.ThrowIfNull(a);
            if (!a.Has("--trace"))
            {
                foreach (string option in new[] { "--telemetry-level", "--capture-content" })
                    if (a.Has(option)) throw new CliUsageException(option + " applies to the trace file. Give one with --trace <file>.");
                return null;
            }
            string? value = a.GetString("--trace");
            if (String.IsNullOrWhiteSpace(value) || value == "-") throw new CliUsageException("--trace needs a file.");
            string path = Path.GetFullPath(env.ResolvePath(value));
            foreach (string option in new[] { "--output", "--markdown", "--journal", "--log-file", "--run-profile" })
            {
                string? other = a.GetString(option);
                if (!String.IsNullOrEmpty(other) && other != "-" && String.Equals(Path.GetFullPath(env.ResolvePath(other)), path, StringComparison.OrdinalIgnoreCase))
                    throw new CliUsageException("--trace and " + option + " name the same file.");
            }
            return path;
        }

        /// <summary>
        /// Create the sink of a trace file, and its folder. The file is created with the first records.
        /// </summary>
        /// <param name="path">Full path, or null for no trace.</param>
        /// <param name="append">True to add to an existing file, as a resumed run does. False to replace it.</param>
        /// <returns>Sink, or null.</returns>
        /// <exception cref="WaffleConfigurationException">The file cannot be written.</exception>
        public static JsonLinesTelemetrySink? Create(string? path, bool append)
        {
            if (path == null) return null;
            try
            {
                if (Directory.Exists(path)) throw new WaffleConfigurationException("The trace file " + path + " is a folder.");
                Directory.CreateDirectory(Path.GetDirectoryName(path) ?? path);
                if (File.Exists(path)) using (File.Open(path, FileMode.Open, FileAccess.Write, FileShare.Read)) { }
            }
            catch (IOException e)
            {
                throw new WaffleConfigurationException("The trace file " + path + " cannot be written: " + e.Message);
            }
            catch (UnauthorizedAccessException e)
            {
                throw new WaffleConfigurationException("The trace file " + path + " cannot be written: " + e.Message);
            }
            return new JsonLinesTelemetrySink(path, append);
        }

        /// <summary>
        /// The telemetry options given on the command line. What is not given comes from the run profile.
        /// </summary>
        /// <param name="a">Parsed arguments. Not null.</param>
        /// <returns>Options.</returns>
        public static TelemetryOptions Options(ParsedArguments a)
        {
            ArgumentNullException.ThrowIfNull(a);
            TelemetryOptions ret = new TelemetryOptions();
            string? level = a.GetString("--telemetry-level");
            if (level != null) ret.Level = Enum.Parse<TelemetryLevelEnum>(level, true);
            string? content = a.GetString("--capture-content");
            if (content != null) ret.CaptureContent = String.Equals(content, "on", StringComparison.Ordinal);
            return ret;
        }

        /// <summary>
        /// Labels that say the records come from this command.
        /// </summary>
        /// <returns>New labels.</returns>
        public static Dictionary<string, string> Labels()
        {
            return new Dictionary<string, string>(StringComparer.Ordinal) { [RunMapper.ExecutorLabel] = Executor };
        }

        /// <summary>
        /// Say where the trace is. Says nothing when no record could be written, which the warnings of the run explain.
        /// </summary>
        /// <param name="env">Environment. Not null.</param>
        /// <param name="sink">Sink, or null.</param>
        /// <param name="quiet">True to say nothing.</param>
        /// <returns>Task.</returns>
        public static async Task AnnounceAsync(CliEnvironment env, JsonLinesTelemetrySink? sink, bool quiet)
        {
            ArgumentNullException.ThrowIfNull(env);
            if (sink == null || quiet || !File.Exists(sink.FilePath)) return;
            await env.Stderr.WriteLineAsync("Wrote " + sink.FilePath).ConfigureAwait(false);
        }
    }
}
