namespace Test.Shared.Core
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Cli;
    using Touchstone.Core;

    /// <summary>
    /// Runs suites for Test.Automated and Test.Aot. A run that proves nothing fails: a name that does not exist, a
    /// selection without tests, or skipped PostgreSQL tests where <see cref="RequirePostgresVariable"/> asks for them.
    /// </summary>
    public static class TestHost
    {
        /// <summary>
        /// Environment variable that makes a skipped PostgreSQL test a failure. 1 or true turns it on. 0, false or
        /// nothing turns it off, and any other value is an error.
        /// </summary>
        public const string RequirePostgresVariable = "WAFFLE_TEST_REQUIRE_POSTGRES";

        /// <summary>
        /// End of the id of every suite that needs PostgreSQL.
        /// </summary>
        public const string PostgresSuffix = "Postgresql";

        /// <summary>
        /// Run suites.
        /// </summary>
        /// <param name="suites">Suites of this host. Not null.</param>
        /// <param name="args">Arguments of Touchstone, and <c>--shard 2/4</c> for the second quarter of the suites. Not null.</param>
        /// <param name="environment">Reads an environment variable. Not null.</param>
        /// <param name="output">Normal output. Not null.</param>
        /// <param name="error">Error output. Not null.</param>
        /// <param name="token">Cancels the run.</param>
        /// <returns>One of the exit codes of <see cref="ConsoleRunner"/>.</returns>
        public static async Task<int> RunAsync(IReadOnlyList<TestSuiteDescriptor> suites, IReadOnlyList<string> args, Func<string, string?> environment, TextWriter output, TextWriter error, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(suites);
            ArgumentNullException.ThrowIfNull(args);
            ArgumentNullException.ThrowIfNull(environment);
            ArgumentNullException.ThrowIfNull(output);
            ArgumentNullException.ThrowIfNull(error);

            List<string> rest = args.ToList();
            ConsoleRunnerOptions options;
            bool sharded = rest.Contains("--shard");
            IReadOnlyList<TestSuiteDescriptor> selected;
            bool postgres;
            try
            {
                postgres = Flag(RequirePostgresVariable, environment(RequirePostgresVariable));
                selected = Shard(suites, rest);
                options = ConsoleRunnerOptions.Parse(rest.ToArray());
            }
            catch (ConsoleArgumentException e)
            {
                await error.WriteLineAsync(e.Message).ConfigureAwait(false);
                await error.WriteLineAsync(ConsoleRunnerOptions.Usage).ConfigureAwait(false);
                return ConsoleRunner.ExitInvalidArguments;
            }
            if (options.ShowHelp)
            {
                await output.WriteLineAsync(ConsoleRunnerOptions.Usage).ConfigureAwait(false);
                return ConsoleRunner.ExitSuccess;
            }

            // A wrong name would run nothing and still pass.
            List<string> unknown = options.Run.Filter.SuiteIds.Except(suites.Select(s => s.SuiteId), StringComparer.Ordinal)
                .Concat(options.Run.Filter.TestIds.Except(suites.SelectMany(s => s.Cases).Select(c => c.TestId), StringComparer.Ordinal)).ToList();
            if (unknown.Count > 0)
            {
                await error.WriteLineAsync("No such suite or test: " + String.Join(", ", unknown) + ". Names must match exactly, and server suites need net10.0.").ConfigureAwait(false);
                return ConsoleRunner.ExitInvalidArguments;
            }
            string? missing = postgres ? MissingPostgres(suites) : null;
            if (missing != null)
            {
                await error.WriteLineAsync(RequirePostgresVariable + " is set, but " + missing).ConfigureAwait(false);
                return ConsoleRunner.ExitFailure;
            }

            RunCounter counter = new RunCounter();
            options.Writer = output;
            options.AdditionalSinks.Add(counter);
            int code = await ConsoleRunner.RunAsync(selected, options, token).ConfigureAwait(false);
            // One shard of a small selection may be empty. scripts/test.sh adds the shards up.
            if (code != ConsoleRunner.ExitSuccess || counter.Ran > 0 || sharded) return code;
            await error.WriteLineAsync("No test ran.").ConfigureAwait(false);
            return ConsoleRunner.ExitFailure;
        }

        private static bool Flag(string name, string? value)
        {
            switch ((value ?? "").Trim().ToLowerInvariant())
            {
                case "1":
                case "true": return true;
                case "":
                case "0":
                case "false": return false;
                default: throw new ConsoleArgumentException(name + " must be 1, true, 0 or false, not '" + value + "'.");
            }
        }

        private static IReadOnlyList<TestSuiteDescriptor> Shard(IReadOnlyList<TestSuiteDescriptor> suites, List<string> args)
        {
            int at = args.IndexOf("--shard");
            if (at < 0) return suites;
            string[] parts = at + 1 < args.Count ? args[at + 1].Split('/') : Array.Empty<string>();
            int index = 0;
            int count = 0;
            if (parts.Length != 2 || !Int32.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out index)
                || !Int32.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out count) || index < 1 || index > count)
                throw new ConsoleArgumentException("--shard needs a value such as 1/4.");
            args.RemoveRange(at, 2);
            return suites.Where((s, i) => i % count == index - 1).ToList();
        }

        private static string? MissingPostgres(IReadOnlyList<TestSuiteDescriptor> suites)
        {
            List<TestCaseDescriptor> cases = suites.Where(s => s.SuiteId.EndsWith(PostgresSuffix, StringComparison.Ordinal)).SelectMany(s => s.Cases).ToList();
            if (cases.Count < 1) return "this program has no PostgreSQL tests. They need net10.0.";
            List<TestCaseDescriptor> skipped = cases.Where(c => c.IsSkipped).ToList();
            if (skipped.Count < 1) return null;
            return skipped.Count.ToString(CultureInfo.InvariantCulture) + " of " + cases.Count.ToString(CultureInfo.InvariantCulture) + " PostgreSQL tests would be skipped: "
                + String.Join("; ", skipped.Select(c => c.SkipReason).Distinct(StringComparer.Ordinal)) + ". The first is " + skipped[0].TestId + ".";
        }
    }
}
