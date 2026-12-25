namespace Waffle.Cli.Profiles
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using Waffle.Cli.Commands;
    using Waffle.Subjects;

    /// <summary>
    /// Saved subject profiles in profiles.json. Profiles never hold secrets: a literal API key and literal header
    /// values are dropped on save; keys are referenced by environment variable name. Not thread safe across
    /// processes; each call reads and writes the whole file.
    /// </summary>
    public class ProfileStore
    {
        private readonly string _Directory;

        /// <summary>
        /// Path of profiles.json.
        /// </summary>
        public string FilePath
        {
            get { return Path.Combine(_Directory, "profiles.json"); }
        }

        /// <summary>
        /// Instantiate a store over a config folder.
        /// </summary>
        /// <param name="directory">Config folder. Created on first save.</param>
        /// <exception cref="ArgumentException">Directory is empty.</exception>
        public ProfileStore(string directory)
        {
            if (String.IsNullOrWhiteSpace(directory)) throw new ArgumentException("The profile folder must not be empty.", nameof(directory));
            _Directory = directory;
        }

        /// <summary>
        /// Profile names, sorted.
        /// </summary>
        /// <returns>Names.</returns>
        /// <exception cref="InvalidDataException">profiles.json is not valid JSON.</exception>
        public List<string> List()
        {
            return Read().Profiles.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
        }

        /// <summary>
        /// Get a profile.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <returns>Spec, or null when not found.</returns>
        /// <exception cref="InvalidDataException">profiles.json is not valid JSON.</exception>
        public SubjectSpec? Get(string? name)
        {
            SubjectSpec? spec;
            if (Read().Profiles.TryGetValue(name ?? "", out spec)) return spec;
            return null;
        }

        /// <summary>
        /// Save or replace a profile, without secrets.
        /// </summary>
        /// <param name="name">Name: letters, digits, dots, dashes and underscores.</param>
        /// <param name="spec">Spec. Not null.</param>
        /// <exception cref="ArgumentNullException">Spec is null.</exception>
        /// <exception cref="ArgumentException">Invalid name.</exception>
        public void Save(string name, SubjectSpec spec)
        {
            CliGuard.NotNull(name, nameof(name));
            ArgumentNullException.ThrowIfNull(spec);
            ValidateName(name);
            ProfileFile file = Read();
            SubjectSpec clean = Clone(spec);
            clean.ApiKey = null;
            clean.Headers = new List<string>();
            file.Profiles[name] = clean;
            Write(file);
        }

        /// <summary>
        /// Delete a profile.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <returns>True when it existed.</returns>
        public bool Delete(string? name)
        {
            ProfileFile file = Read();
            bool removed = file.Profiles.Remove(name ?? "");
            if (removed) Write(file);
            return removed;
        }

        /// <summary>
        /// Copy a spec.
        /// </summary>
        /// <param name="spec">Spec.</param>
        /// <returns>Deep copy.</returns>
        public static SubjectSpec Clone(SubjectSpec spec)
        {
            ArgumentNullException.ThrowIfNull(spec);
            string json = JsonSerializer.Serialize(spec, CliJsonContext.Default.SubjectSpec);
            return JsonSerializer.Deserialize(json, CliJsonContext.Default.SubjectSpec) ?? new SubjectSpec();
        }

        private static void ValidateName(string name)
        {
            if (String.IsNullOrWhiteSpace(name)) throw new ArgumentException("A profile name is required.", nameof(name));
            foreach (char c in name)
            {
                if (!(Char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == '.'))
                    throw new ArgumentException("Profile name '" + name + "' may only contain letters, digits, dots, dashes and underscores.", nameof(name));
            }
        }

        private ProfileFile Read()
        {
            if (!File.Exists(FilePath)) return new ProfileFile();
            try
            {
                string json = File.ReadAllText(FilePath, Encoding.UTF8);
                return JsonSerializer.Deserialize(json, CliJsonContext.Default.ProfileFile) ?? new ProfileFile();
            }
            catch (JsonException e)
            {
                throw new InvalidDataException("Profile file " + FilePath + " is not valid JSON: " + e.Message, e);
            }
            catch (ArgumentException e)
            {
                throw new InvalidDataException("Profile file " + FilePath + " has a value that is not allowed: " + e.Message, e);
            }
        }

        private void Write(ProfileFile file)
        {
            Directory.CreateDirectory(_Directory);
            string json = JsonSerializer.Serialize(file, CliJsonContext.Default.ProfileFile);
            SafeFile.WriteText(FilePath, json);
        }
    }
}
