namespace Waffle.Graders
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Graders by type. Registration is in code, so the registry works under native AOT. Thread safe.
    /// </summary>
    public class GraderRegistry
    {
        private readonly Dictionary<string, IGrader> _Graders = new Dictionary<string, IGrader>(StringComparer.Ordinal);
        private readonly object _Lock = new object();

        /// <summary>
        /// Types of the registered graders, sorted.
        /// </summary>
        public List<string> Types
        {
            get
            {
                lock (_Lock) return _Graders.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
            }
        }

        /// <summary>
        /// Register a grader, replacing any grader of the same type.
        /// </summary>
        /// <param name="grader">Grader. Not null.</param>
        /// <exception cref="ArgumentNullException">Grader is null.</exception>
        public void Register(IGrader grader)
        {
            ArgumentNullException.ThrowIfNull(grader);
            lock (_Lock) _Graders[grader.Type] = grader;
        }

        /// <summary>
        /// Find a grader by type.
        /// </summary>
        /// <param name="type">Type.</param>
        /// <returns>Grader, or null.</returns>
        public IGrader? Find(string? type)
        {
            if (String.IsNullOrEmpty(type)) return null;
            lock (_Lock)
            {
                IGrader? g;
                return _Graders.TryGetValue(type, out g) ? g : null;
            }
        }
    }
}
