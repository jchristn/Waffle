namespace Waffle.Cli.Tui.Services
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cli.Profiles;
    using Waffle.Cli.Tui.Screens;
    using Waffle.Subjects;

    /// <summary>
    /// Saved subjects (profiles) plus models discovered at endpoints during this session, with the last connection
    /// check of each. One catalog per shell (see For), so discoveries and checks survive leaving the Models screen.
    /// Use on the UI loop.
    /// </summary>
    public class ModelCatalog
    {
        private readonly List<ModelChoice> _Discovered = new List<ModelChoice>();
        private readonly Dictionary<string, ConnectionCheck> _Checks = new Dictionary<string, ConnectionCheck>(StringComparer.Ordinal);
        private readonly HashSet<string> _Checking = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>
        /// Models discovered this session.
        /// </summary>
        public IReadOnlyList<ModelChoice> Discovered
        {
            get { return _Discovered; }
        }

        /// <summary>
        /// The catalog of a shell (the same as <see cref="WaffleTuiShell.Models"/>).
        /// </summary>
        /// <param name="shell">Shell. Not null.</param>
        /// <returns>Catalog.</returns>
        /// <exception cref="ArgumentNullException">Shell is null.</exception>
        public static ModelCatalog For(WaffleTuiShell shell)
        {
            ArgumentNullException.ThrowIfNull(shell);
            return shell.Models;
        }

        /// <summary>
        /// Saved subjects (by name) followed by discovered models that are not saved.
        /// </summary>
        /// <param name="profiles">Profile store. Not null.</param>
        /// <returns>Entries.</returns>
        /// <exception cref="ArgumentNullException">Profiles is null.</exception>
        public List<ModelChoice> Entries(ProfileStore profiles)
        {
            ArgumentNullException.ThrowIfNull(profiles);
            List<ModelChoice> list = new List<ModelChoice>();
            foreach (string name in profiles.List())
            {
                SubjectSpec? spec = profiles.Get(name);
                if (spec != null) list.Add(new ModelChoice { Spec = spec, Source = "saved", Name = name });
            }
            HashSet<string> saved = new HashSet<string>(list.Select(c => c.Key), StringComparer.Ordinal);
            list.AddRange(_Discovered.Where(d => !saved.Contains(d.Key)));
            return list;
        }

        /// <summary>
        /// Add discovered models for a spec's endpoint.
        /// </summary>
        /// <param name="endpoint">The spec used for discovery (provider, endpoint, key variable). Not null.</param>
        /// <param name="models">Model ids. Not null.</param>
        /// <returns>How many were new.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public int AddDiscovered(SubjectSpec endpoint, IEnumerable<string> models)
        {
            ArgumentNullException.ThrowIfNull(endpoint);
            ArgumentNullException.ThrowIfNull(models);
            int added = 0;
            foreach (string id in models)
            {
                SubjectSpec spec = endpoint.Clone();
                spec.Model = id;
                spec.ApiKey = null;
                ModelChoice choice = new ModelChoice { Spec = spec, Source = "discovered" };
                if (_Discovered.Any(d => d.Key == choice.Key)) continue;
                _Discovered.Add(choice);
                added++;
            }
            return added;
        }

        /// <summary>
        /// Forget a discovered model.
        /// </summary>
        /// <param name="choice">Model. Not null.</param>
        /// <returns>True when it was removed.</returns>
        /// <exception cref="ArgumentNullException">Choice is null.</exception>
        public bool RemoveDiscovered(ModelChoice choice)
        {
            ArgumentNullException.ThrowIfNull(choice);
            return _Discovered.RemoveAll(d => d.Key == choice.Key) > 0;
        }

        /// <summary>
        /// The last connection check of a model, or null.
        /// </summary>
        /// <param name="choice">Model. Not null.</param>
        /// <returns>Check or null.</returns>
        public ConnectionCheck? CheckOf(ModelChoice choice)
        {
            ArgumentNullException.ThrowIfNull(choice);
            ConnectionCheck? check;
            return _Checks.TryGetValue(choice.Key, out check) ? check : null;
        }

        /// <summary>
        /// True while a check of the model runs.
        /// </summary>
        /// <param name="choice">Model. Not null.</param>
        /// <returns>True when checking.</returns>
        public bool IsChecking(ModelChoice choice)
        {
            ArgumentNullException.ThrowIfNull(choice);
            return _Checking.Contains(choice.Key);
        }

        /// <summary>
        /// Mark a check as started.
        /// </summary>
        /// <param name="choice">Model. Not null.</param>
        /// <returns>False when a check of the model already runs.</returns>
        public bool BeginCheck(ModelChoice choice)
        {
            ArgumentNullException.ThrowIfNull(choice);
            return _Checking.Add(choice.Key);
        }

        /// <summary>
        /// Record a finished check.
        /// </summary>
        /// <param name="choice">Model. Not null.</param>
        /// <param name="check">Result. Not null.</param>
        public void EndCheck(ModelChoice choice, ConnectionCheck check)
        {
            ArgumentNullException.ThrowIfNull(choice);
            ArgumentNullException.ThrowIfNull(check);
            _Checking.Remove(choice.Key);
            _Checks[choice.Key] = check;
        }
    }
}
