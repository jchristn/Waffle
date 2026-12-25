namespace Waffle.Graders
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Named checkers available to the checker grader. Registration is in code (no assembly scanning), so the
    /// registry works under native AOT. Thread safe for reads after registration; register before a run starts.
    /// </summary>
    public class CheckerRegistry
    {
        private readonly Dictionary<string, ICaseChecker> _Checkers = new Dictionary<string, ICaseChecker>(StringComparer.Ordinal);
        private readonly object _Lock = new object();

        /// <summary>
        /// Names of the registered checkers, sorted.
        /// </summary>
        public List<string> Names
        {
            get
            {
                lock (_Lock) return _Checkers.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
            }
        }

        /// <summary>
        /// Register a checker, replacing any checker with the same name.
        /// </summary>
        /// <param name="checker">Checker. Not null.</param>
        /// <exception cref="ArgumentNullException">Checker is null.</exception>
        public void Register(ICaseChecker checker)
        {
            ArgumentNullException.ThrowIfNull(checker);
            lock (_Lock) _Checkers[checker.Name] = checker;
        }

        /// <summary>
        /// Find a checker by name.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <returns>The checker, or null.</returns>
        public ICaseChecker? Find(string name)
        {
            ArgumentNullException.ThrowIfNull(name);
            if (String.IsNullOrEmpty(name)) return null;
            lock (_Lock)
            {
                ICaseChecker? checker;
                return _Checkers.TryGetValue(name, out checker) ? checker : null;
            }
        }
    }
}
