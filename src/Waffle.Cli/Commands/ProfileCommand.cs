namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cli.Arguments;
    using Waffle.Cli.Profiles;
    using Waffle.Subjects;
    using Waffle.Exceptions;

    /// <summary>
    /// waffle profile save|list|show|delete: saved subject profiles (no secrets).
    /// </summary>
    public class ProfileCommand : ICliCommand
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "profile"; }
        }

        /// <inheritdoc />
        public string Summary
        {
            get { return "Save, list, show or delete subject profiles (environment variable names only, never key values)."; }
        }

        /// <inheritdoc />
        public string UsageLine
        {
            get { return "profile save <name> [subject options] | list | show <name> | delete <name>"; }
        }

        /// <inheritdoc />
        public int MaxPositionals
        {
            get { return 2; }
        }

        /// <inheritdoc />
        public List<OptionDefinition> Options()
        {
            return OptionTables.Profile();
        }

        /// <inheritdoc />
        public async Task<int> ExecuteAsync(CliEnvironment env, ParsedArguments a, CancellationToken token)
        {
            CliGuard.NotNull(env, nameof(env));
            CliGuard.NotNull(a, nameof(a));
            if (a.Positionals.Count < 1) throw new CliUsageException("profile needs one of: save, list, show, delete.");
            ProfileStore store = new ProfileStore(env.ResolveConfigDirectory());
            string action = a.Positionals[0];
            string? name = a.Positionals.Count > 1 ? a.Positionals[1] : null;
            try
            {
                switch (action)
                {
                    case "list":
                        if (store.List().Count < 1)
                        {
                            await env.Stderr.WriteLineAsync("No saved profiles in " + store.FilePath + ". Save one with 'waffle profile save <name> --model ...'.").ConfigureAwait(false);
                            return ExitCodes.Success;
                        }
                        foreach (string n in store.List())
                        {
                            SubjectSpec? s = store.Get(n);
                            await env.Stdout.WriteLineAsync(n.PadRight(20) + (s == null ? "" : s.Access + " " + (s.Access == "api" ? s.Provider + " " : "") + s.Model)).ConfigureAwait(false);
                        }
                        return ExitCodes.Success;
                    case "show":
                        if (name == null) throw new CliUsageException("profile show needs a name.");
                        SubjectSpec? spec = store.Get(name);
                        if (spec == null) throw new WaffleConfigurationException("Profile '" + name + "' not found.");
                        await env.Stdout.WriteLineAsync(JsonSerializer.Serialize(spec, CliJsonContext.Default.SubjectSpec)).ConfigureAwait(false);
                        return ExitCodes.Success;
                    case "delete":
                        if (name == null) throw new CliUsageException("profile delete needs a name.");
                        if (!store.Delete(name)) throw new WaffleConfigurationException("Profile '" + name + "' not found.");
                        await env.Stderr.WriteLineAsync("Deleted profile " + name).ConfigureAwait(false);
                        return ExitCodes.Success;
                    case "save":
                        if (name == null) throw new CliUsageException("profile save needs a name.");
                        SubjectSpec toSave = RunOptionsMapper.ToSubjectSpec(a, null, n => null);
                        if (!String.IsNullOrEmpty(toSave.ApiKey) || toSave.Headers.Count > 0)
                            await env.Stderr.WriteLineAsync("Note: literal API keys and header values are not saved; use --api-key-env and --header-env.").ConfigureAwait(false);
                        bool existed = store.Get(name) != null;
                        store.Save(name, toSave);
                        await env.Stderr.WriteLineAsync((existed ? "Replaced the existing profile " : "Saved profile ") + name + " in " + store.FilePath).ConfigureAwait(false);
                        return ExitCodes.Success;
                    default:
                        throw new CliUsageException("Unknown profile action '" + action + "'. Use save, list, show or delete.");
                }
            }
            catch (ArgumentException e)
            {
                throw new CliUsageException(CliText.WithoutParameterName(e));
            }
            catch (InvalidDataException e)
            {
                await env.Stderr.WriteLineAsync("Error: " + e.Message).ConfigureAwait(false);
                return ExitCodes.Failure;
            }
        }
    }
}
