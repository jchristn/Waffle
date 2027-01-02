namespace Waffle.Generators.Grounding.Sources
{
    using System;

    /// <summary>
    /// A source that gives the value of one setting of a product: official or from the community, a draft or not, and what it replaces.
    /// </summary>
    internal sealed class DatedSource
    {
        internal int Id { get; }

        internal string Title { get; }

        internal bool Official { get; }

        internal bool Draft { get; }

        /// <summary>
        /// Id of the source that it replaces, or 0.
        /// </summary>
        internal int Replaces { get; }

        internal int Day { get; }

        internal string Product { get; }

        internal int Setting { get; }

        internal int Value { get; }

        internal DatedSource(int id, string title, bool official, bool draft, int replaces, int day, string product, int setting, int value)
        {
            ArgumentNullException.ThrowIfNull(title);
            ArgumentNullException.ThrowIfNull(product);
            Id = id;
            Title = title;
            Official = official;
            Draft = draft;
            Replaces = replaces;
            Day = day;
            Product = product;
            Setting = setting;
            Value = value;
        }
    }
}
