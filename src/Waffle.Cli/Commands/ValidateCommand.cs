namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cli.Arguments;
    using Waffle.Exceptions;
    using Waffle.Suites;

    /// <summary>
    /// waffle validate: validate suite folders (or the built-in suites) against the case format.
    /// </summary>
    public class ValidateCommand : ICliCommand
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "validate"; }
        }

        /// <inheritdoc />
        public string Summary
        {
            get { return "Validate a suite folder against the case format (built-in suites when no folder is given)."; }
        }

        /// <inheritdoc />
        public string UsageLine
        {
            get { return "validate [--suite-dir <dir>]..."; }
        }

        /// <inheritdoc />
        public int MaxPositionals
        {
            get { return Int32.MaxValue; }
        }

        /// <inheritdoc />
        public List<OptionDefinition> Options()
        {
            return OptionTables.Validate();
        }

        /// <inheritdoc />
        public async Task<int> ExecuteAsync(CliEnvironment env, ParsedArguments a, CancellationToken token)
        {
            CliGuard.NotNull(env, nameof(env));
            CliGuard.NotNull(a, nameof(a));
            List<string?> targets = new List<string?>();
            foreach (string d in a.GetStrings("--suite-dir")) targets.Add(env.ResolvePath(d));
            foreach (string p in a.Positionals) targets.Add(env.ResolvePath(p));
            if (targets.Count < 1) targets.Add(null);

            WaffleEvaluator evaluator = new WaffleEvaluator();
            bool allValid = true;
            foreach (string? target in targets)
            {
                string name = target ?? "built-in suites";
                SuiteValidationResult result;
                try
                {
                    result = await evaluator.ValidateSuitesAsync(target, token).ConfigureAwait(false);
                }
                catch (SuiteValidationException e)
                {
                    allValid = false;
                    await env.Stdout.FlushAsync(token).ConfigureAwait(false);
                    await env.Stderr.WriteLineAsync("INVALID " + name + ": " + e.Message).ConfigureAwait(false);
                    continue;
                }
                if (target != null && result.Suites < 1 && result.Errors.Count < 1)
                {
                    result.Valid = false;
                    result.Errors.Add("no suite files found in " + target + " (a suite is a .json file with schemaVersion, id, dimension and templates; see docs/CASE_FORMAT.md)");
                }
                foreach (string w in result.Warnings) await env.Stderr.WriteLineAsync("  warning: " + w).ConfigureAwait(false);
                foreach (string e in result.Errors) await env.Stderr.WriteLineAsync("  error: " + e).ConfigureAwait(false);
                string counts = Count(result.Suites, "suite") + ", " + Count(result.Templates, "template") + ", " + Count(result.Cases, "case") + " self-tested";
                if (result.Valid)
                {
                    await env.Stdout.WriteLineAsync("VALID " + name + ": " + counts).ConfigureAwait(false);
                }
                else
                {
                    allValid = false;
                    await env.Stdout.FlushAsync(token).ConfigureAwait(false);
                    await env.Stderr.WriteLineAsync("INVALID " + name + ": " + counts).ConfigureAwait(false);
                }
            }
            await env.Stdout.FlushAsync(token).ConfigureAwait(false);
            return allValid ? ExitCodes.Success : ExitCodes.Failure;
        }

        private static string Count(int n, string noun)
        {
            return Waffle.Cli.Console.ProgressPrinter.Count(n, noun);
        }
    }
}
