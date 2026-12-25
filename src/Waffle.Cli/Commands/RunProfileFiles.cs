namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using Waffle.Cli.Arguments;
    using Waffle.Configuration;
    using Waffle.Exceptions;

    /// <summary>
    /// Finds run profiles: a file, a profile in the run-profiles folder of the configuration folder, or a built-in one, in
    /// that order. Thread safe (stateless).
    /// </summary>
    public static class RunProfileFiles
    {
        /// <summary>
        /// The user's own run profiles: run-profiles in the configuration folder.
        /// </summary>
        /// <param name="env">Environment. Not null.</param>
        /// <returns>Full path. The folder may not exist.</returns>
        public static string Folder(CliEnvironment env)
        {
            ArgumentNullException.ThrowIfNull(env);
            return Path.Combine(env.ResolveConfigDirectory(), "run-profiles");
        }

        /// <summary>
        /// Names of the user's own run profiles.
        /// </summary>
        /// <param name="env">Environment. Not null.</param>
        /// <returns>Names in order, empty without the folder.</returns>
        public static List<string> OwnNames(CliEnvironment env)
        {
            CliGuard.NotNull(env, nameof(env));
            string folder = Folder(env);
            if (!Directory.Exists(folder)) return new List<string>();
            return Directory.GetFiles(folder, "*.json").Select(f => Path.GetFileNameWithoutExtension(f)).OrderBy(n => n, StringComparer.Ordinal).ToList();
        }

        /// <summary>
        /// The file a value refers to: an existing file, or a profile in the user's folder.
        /// </summary>
        /// <param name="env">Environment. Not null.</param>
        /// <param name="value">File or name. Not blank.</param>
        /// <returns>Full path, or null when the value is no file (it may be a built-in name).</returns>
        public static string? FindFile(CliEnvironment env, string value)
        {
            ArgumentNullException.ThrowIfNull(env);
            ArgumentException.ThrowIfNullOrWhiteSpace(value);
            string path = env.ResolvePath(value);
            if (File.Exists(path)) return path;
            if (value.IndexOfAny(new char[] { '/', '\\' }) >= 0) return null;
            string own = Path.Combine(Folder(env), value + ".json");
            return File.Exists(own) ? own : null;
        }

        /// <summary>
        /// Read the text of a run profile.
        /// </summary>
        /// <param name="env">Environment. Not null.</param>
        /// <param name="value">File or name.</param>
        /// <returns>JSON text, not checked.</returns>
        /// <exception cref="CliUsageException">Nothing has that name.</exception>
        public static string ReadText(CliEnvironment env, string? value)
        {
            ArgumentNullException.ThrowIfNull(env);
            if (String.IsNullOrWhiteSpace(value)) throw new CliUsageException("A run profile needs a file or a name.");
            string? file = FindFile(env, value);
            if (file != null) return File.ReadAllText(file, Encoding.UTF8);
            return RunProfileLibrary.Text(value) ?? throw new CliUsageException("Run profile '" + value + "' is neither a file nor a known name. Known names: "
                + String.Join(", ", OwnNames(env).Concat(RunProfileLibrary.Names).Distinct(StringComparer.Ordinal)) + ".");
        }

        /// <summary>
        /// Load a run profile.
        /// </summary>
        /// <param name="env">Environment. Not null.</param>
        /// <param name="value">File or name.</param>
        /// <returns>Profile.</returns>
        /// <exception cref="CliUsageException">Nothing has that name, or the profile is invalid.</exception>
        public static RunProfile Load(CliEnvironment env, string? value)
        {
            CliGuard.NotNull(env, nameof(env));
            string text = ReadText(env, value);
            try
            {
                return RunProfileJson.Parse(text);
            }
            catch (WaffleConfigurationException e)
            {
                throw new CliUsageException("Run profile '" + value + "': " + e.Message);
            }
        }

        /// <summary>
        /// The judge names a profile uses, at any scope.
        /// </summary>
        /// <param name="profile">Profile, or null.</param>
        /// <returns>Names in order.</returns>
        public static List<string> JudgeNames(RunProfile? profile)
        {
            if (profile == null) return new List<string>();
            List<RunSettings> settings = new List<RunSettings> { profile.Defaults };
            StepProfile? judging;
            if (profile.Steps.TryGetValue(RunStepEnum.Judging, out judging) && judging != null)
            {
                settings.Add(judging.Settings);
                settings.AddRange(judging.Scopes.Values.SelectMany(s => s.Values));
            }
            return settings.Where(s => s != null && !String.IsNullOrWhiteSpace(s.Judge)).Select(s => s.Judge!).Distinct(StringComparer.Ordinal).OrderBy(n => n, StringComparer.Ordinal).ToList();
        }
    }
}
