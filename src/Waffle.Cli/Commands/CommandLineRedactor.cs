namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cli.Arguments;
    using Waffle.Reporting;

    /// <summary>
    /// Builds the command line recorded in reports, with every secret replaced by ***. Thread safe (stateless).
    /// </summary>
    public static class CommandLineRedactor
    {
        private static readonly HashSet<string> _EndpointOptions = new HashSet<string>(StringComparer.Ordinal) { "--endpoint", "--judge-endpoint" };

        /// <summary>
        /// Build the redacted command line.
        /// </summary>
        /// <param name="args">Full argument list including the command name.</param>
        /// <param name="options">Option table, to find secret options.</param>
        /// <param name="secrets">Secret values to scrub wherever they appear.</param>
        /// <returns>Command line starting with "waffle".</returns>
        public static string Build(IReadOnlyList<string> args, IEnumerable<OptionDefinition>? options, IEnumerable<string>? secrets)
        {
            return Build(args, options, secrets, false);
        }

        /// <summary>
        /// Build the recorded command line, optionally hiding endpoint hosts as --redact-endpoint asks.
        /// </summary>
        /// <param name="args">Arguments, starting with the command name.</param>
        /// <param name="options">Option table (secret options are redacted).</param>
        /// <param name="secrets">Secret values to replace wherever they appear.</param>
        /// <param name="redactEndpoints">True to replace the host of every endpoint option with ***.</param>
        /// <returns>Command line.</returns>
        public static string Build(IReadOnlyList<string> args, IEnumerable<OptionDefinition>? options, IEnumerable<string>? secrets, bool redactEndpoints)
        {
            ArgumentNullException.ThrowIfNull(args);
            HashSet<string> secretOptions = new HashSet<string>((options ?? Enumerable.Empty<OptionDefinition>()).Where(o => o.Secret).Select(o => o.Name), StringComparer.Ordinal);
            List<string> secretValues = (secrets ?? Enumerable.Empty<string>()).Where(s => !String.IsNullOrEmpty(s)).ToList();
            List<string> parts = new List<string> { "waffle" };
            for (int i = 0; i < args.Count; i++)
            {
                string a = args[i] ?? "";
                int eq = a.IndexOf('=');
                if (a.StartsWith("--", StringComparison.Ordinal) && eq > 0 && secretOptions.Contains(a.Substring(0, eq)))
                {
                    parts.Add(a.Substring(0, eq) + "=" + RedactValue(a.Substring(0, eq), a.Substring(eq + 1)));
                    continue;
                }
                if (eq > 0 && _EndpointOptions.Contains(a.Substring(0, eq)))
                {
                    parts.Add(a.Substring(0, eq) + "=" + Endpoint(a.Substring(eq + 1), redactEndpoints));
                    continue;
                }
                if (_EndpointOptions.Contains(a) && i + 1 < args.Count)
                {
                    parts.Add(a);
                    parts.Add(Endpoint(args[++i] ?? "", redactEndpoints));
                    continue;
                }
                if (secretOptions.Contains(a) && i + 1 < args.Count)
                {
                    parts.Add(a);
                    parts.Add(RedactValue(a, args[++i] ?? ""));
                    continue;
                }
                parts.Add(a);
            }
            StringBuilder sb = new StringBuilder();
            foreach (string p in parts)
            {
                string scrubbed = p;
                foreach (string s in secretValues) scrubbed = scrubbed.Replace(s, "***", StringComparison.Ordinal);
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(Quote(scrubbed));
            }
            return sb.ToString();
        }

        private static string Endpoint(string url, bool redact)
        {
            // User info and the query can hold credentials, so they are left out either way.
            return (redact ? ReportRedactor.RedactEndpoint(url) : ReportRedactor.RemoveCredentials(url)) ?? "***";
        }

        private static string RedactValue(string option, string value)
        {
            if (option == "--header")
            {
                int colon = value.IndexOf(':');
                if (colon > 0) return value.Substring(0, colon) + ": ***";
            }
            return "***";
        }

        private static string Quote(string s)
        {
            if (s.Length > 0 && s.All(c => Char.IsLetterOrDigit(c) || "-_./:=,@+*".IndexOf(c) >= 0)) return s;
            return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        }
    }
}
