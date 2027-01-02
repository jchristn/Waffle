namespace Waffle.Generators.Grounding.Sources
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One edition of a list of models or of the service terms of a country.
    /// </summary>
    internal sealed class ServiceEdition
    {
        internal string Name { get; }

        internal string Title { get; }

        /// <summary>
        /// First day, counted from the first day of the first year.
        /// </summary>
        internal int Start { get; }

        internal IReadOnlyList<int[]> Values { get; }

        internal ServiceEdition(string name, string title, int start, IReadOnlyList<int[]> values)
        {
            ArgumentNullException.ThrowIfNull(name);
            ArgumentNullException.ThrowIfNull(title);
            ArgumentNullException.ThrowIfNull(values);
            Name = name;
            Title = title;
            Start = start;
            Values = values;
        }
    }
}
