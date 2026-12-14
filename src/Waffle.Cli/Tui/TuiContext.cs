namespace Waffle.Cli.Tui
{
    using System;
    using System.IO;
    using Waffle.Cli.Profiles;
    using Waffle.Subjects;

    /// <summary>
    /// Services shared by the TUI screens: launch options, settings, saved subjects, the evaluator and subject
    /// construction. The TUI adds no behavior of its own; everything goes through the library and CLI types.
    /// </summary>
    public class TuiContext
    {
        /// <summary>
        /// Launch options. Never null.
        /// </summary>
        public TuiLaunchOptions Options { get; }

        /// <summary>
        /// Current settings. Never null.
        /// </summary>
        public CliSettings Settings { get; set; }

        /// <summary>
        /// Settings store, or null when settings are not persisted (tests).
        /// </summary>
        public CliSettingsStore? SettingsStore { get; }

        /// <summary>
        /// Saved subject profiles (environment variable names only, never key values). Never null.
        /// </summary>
        public ProfileStore Profiles { get; }

        /// <summary>
        /// The evaluator used for runs, plans and comparisons. Never null.
        /// </summary>
        public WaffleEvaluator Evaluator { get; }

        /// <summary>
        /// Instantiate the context.
        /// </summary>
        /// <param name="options">Launch options. Not null.</param>
        /// <param name="profiles">Profile store. Not null.</param>
        /// <param name="settingsStore">Settings store, or null.</param>
        /// <param name="evaluator">Evaluator, or null for a new one.</param>
        /// <exception cref="ArgumentNullException">Options or profiles is null.</exception>
        public TuiContext(TuiLaunchOptions options, ProfileStore profiles, CliSettingsStore? settingsStore, WaffleEvaluator? evaluator)
        {
            ArgumentNullException.ThrowIfNull(options);
            ArgumentNullException.ThrowIfNull(profiles);
            Options = options;
            Profiles = profiles;
            SettingsStore = settingsStore;
            Settings = options.Settings ?? new CliSettings();
            Evaluator = evaluator ?? new WaffleEvaluator();
        }

        /// <summary>
        /// The results folder: the launch option when given, otherwise the settings value, resolved against the
        /// current directory.
        /// </summary>
        public string ResultsDirectory
        {
            get
            {
                string dir = !String.IsNullOrEmpty(Options.ResultsDirectory) ? Options.ResultsDirectory : Settings.ResultsDirectory;
                if (String.IsNullOrEmpty(dir)) dir = "results";
                if (Path.IsPathRooted(dir)) return dir;
                return Path.GetFullPath(Path.Combine(Options.Env.CurrentDirectory, dir));
            }
        }

        /// <summary>
        /// Build a subject from a spec, through the environment's factory override when set.
        /// </summary>
        /// <param name="spec">Spec. Not null.</param>
        /// <returns>The subject and its secret values.</returns>
        /// <exception cref="ArgumentNullException">Spec is null.</exception>
        /// <exception cref="Waffle.Exceptions.WaffleConfigurationException">The spec is invalid.</exception>
        public SubjectBuildResult BuildSubject(SubjectSpec spec)
        {
            ArgumentNullException.ThrowIfNull(spec);
            if (Options.Env.SubjectFactoryOverride != null) return Options.Env.SubjectFactoryOverride(spec);
            return SubjectFactory.Create(spec, Options.Env.GetEnvironmentVariable);
        }

        /// <summary>
        /// Persist the current settings when a store is configured.
        /// </summary>
        public void SaveSettings()
        {
            if (SettingsStore != null) SettingsStore.Save(Settings);
        }
    }
}
