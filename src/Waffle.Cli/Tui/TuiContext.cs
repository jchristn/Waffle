namespace Waffle.Cli.Tui
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using Waffle.Cli.Profiles;
    using Waffle.Subjects;

    /// <summary>
    /// Services shared by the TUI screens: launch options, settings, saved subjects, the evaluator and subject
    /// construction. The TUI adds no behavior of its own; everything goes through the library and CLI types.
    /// </summary>
    public class TuiContext
    {
        private Func<WaffleEvaluator>? _EvaluatorFactory = null;
        private CliSettings _Settings;

        /// <summary>
        /// Launch options. Never null.
        /// </summary>
        public TuiLaunchOptions Options { get; }

        /// <summary>
        /// Current settings. Never null.
        /// Not null.
        /// </summary>
        public CliSettings Settings
        {
            get { return _Settings; }
            set { _Settings = CliGuard.NotNull(value); }
        }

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
        /// Creates evaluators for runs, or null for a new WaffleEvaluator each time.
        /// </summary>
        public Func<WaffleEvaluator>? EvaluatorFactory
        {
            get { return _EvaluatorFactory; }
            set { _EvaluatorFactory = value; }
        }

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
            _Settings = options.Settings ?? new CliSettings();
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
        /// The suite folders from the settings, as full paths, without blanks or repeats.
        /// </summary>
        public List<string> SuiteFolders
        {
            get
            {
                List<string> list = new List<string>();
                foreach (string dir in Settings.SuiteDirectories ?? new List<string>())
                {
                    if (String.IsNullOrWhiteSpace(dir)) continue;
                    string full = Options.Env.ResolvePath(dir.Trim());
                    if (!list.Contains(full)) list.Add(full);
                }
                return list;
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
        /// A new evaluator for one run. Each run needs its own, because event hooks are per evaluator. Tests can
        /// replace the factory.
        /// </summary>
        /// <returns>Evaluator.</returns>
        public WaffleEvaluator NewEvaluator()
        {
            return _EvaluatorFactory != null ? _EvaluatorFactory() : new WaffleEvaluator();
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
