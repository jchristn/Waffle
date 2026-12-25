namespace Waffle.Cli.Profiles
{
    using System;
    using System.IO;
    using System.Text;
    using System.Text.Json;
    using Waffle.Cli.Commands;

    /// <summary>
    /// Reads and writes settings.json in the config folder. Not thread safe across processes.
    /// </summary>
    public class CliSettingsStore
    {
        private readonly string _Directory;

        /// <summary>
        /// Path of settings.json.
        /// </summary>
        public string FilePath
        {
            get { return Path.Combine(_Directory, "settings.json"); }
        }

        /// <summary>
        /// Instantiate a store over a config folder.
        /// </summary>
        /// <param name="directory">Config folder. Created on first save.</param>
        /// <exception cref="ArgumentException">Directory is empty.</exception>
        public CliSettingsStore(string directory)
        {
            if (String.IsNullOrWhiteSpace(directory)) throw new ArgumentException("The settings folder must not be empty.", nameof(directory));
            _Directory = directory;
        }

        /// <summary>
        /// Load settings; defaults when the file does not exist or cannot be parsed.
        /// </summary>
        /// <returns>Settings.</returns>
        public CliSettings Load()
        {
            if (!File.Exists(FilePath)) return new CliSettings();
            try
            {
                string json = File.ReadAllText(FilePath, Encoding.UTF8);
                return JsonSerializer.Deserialize(json, CliJsonContext.Default.CliSettings) ?? new CliSettings();
            }
            catch (Exception e) when (e is JsonException || e is ArgumentException)
            {
                return new CliSettings();
            }
            catch (IOException)
            {
                return new CliSettings();
            }
        }

        /// <summary>
        /// Save settings.
        /// </summary>
        /// <param name="settings">Settings. Not null.</param>
        /// <exception cref="ArgumentNullException">Settings is null.</exception>
        public void Save(CliSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            Directory.CreateDirectory(_Directory);
            string json = JsonSerializer.Serialize(settings, CliJsonContext.Default.CliSettings);
            SafeFile.WriteText(FilePath, json);
        }
    }
}
