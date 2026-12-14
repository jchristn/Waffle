namespace Waffle.Generators
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Case generators by name. Registration is in code, so the registry works under native AOT. Thread safe.
    /// </summary>
    public class GeneratorRegistry
    {
        private readonly Dictionary<string, ICaseGenerator> _Generators = new Dictionary<string, ICaseGenerator>(StringComparer.Ordinal);
        private readonly object _Lock = new object();

        /// <summary>
        /// Names of the registered generators, sorted.
        /// </summary>
        public List<string> Names
        {
            get
            {
                lock (_Lock) return _Generators.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
            }
        }

        /// <summary>
        /// Register a generator, replacing any generator with the same name.
        /// </summary>
        /// <param name="generator">Generator. Not null.</param>
        /// <exception cref="ArgumentNullException">Generator is null.</exception>
        public void Register(ICaseGenerator generator)
        {
            ArgumentNullException.ThrowIfNull(generator);
            lock (_Lock) _Generators[generator.Name] = generator;
        }

        /// <summary>
        /// Find a generator by name.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <returns>Generator, or null.</returns>
        public ICaseGenerator? Find(string? name)
        {
            if (String.IsNullOrEmpty(name)) return null;
            lock (_Lock)
            {
                ICaseGenerator? g;
                return _Generators.TryGetValue(name, out g) ? g : null;
            }
        }
    }
}
