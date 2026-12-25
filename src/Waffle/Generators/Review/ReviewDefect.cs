namespace Waffle.Generators.Review
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A defect that can be seeded into a snippet. Immutable apart from what the lists hold; treat them as read only.
    /// </summary>
    public class ReviewDefect
    {
        /// <summary>
        /// Id, unique within the snippet.
        /// </summary>
        public string Id { get; }

        /// <summary>
        /// What is wrong and what it causes, as a good finding would say it. May hold $names$.
        /// </summary>
        public string Description { get; }

        /// <summary>
        /// Keywords that recognize a finding about the defect. May hold $names$.
        /// </summary>
        public IReadOnlyList<string> Keywords { get; }

        /// <summary>
        /// Replacement text by region. An empty text removes the region.
        /// </summary>
        public Dictionary<string, string> Edits { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>
        /// Regions next to the replaced ones that a right finding may name instead.
        /// </summary>
        public List<string> Also { get; } = new List<string>();

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="id">Id. Not blank.</param>
        /// <param name="description">Description. Not blank.</param>
        /// <param name="keywords">Keywords. At least one.</param>
        /// <exception cref="ArgumentException">An argument is blank or there are no keywords.</exception>
        public ReviewDefect(string id, string description, params string[] keywords)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            ArgumentException.ThrowIfNullOrWhiteSpace(description);
            ArgumentNullException.ThrowIfNull(keywords);
            if (keywords.Length < 1) throw new ArgumentException("A defect needs keywords.", nameof(keywords));
            Id = id;
            Description = description;
            Keywords = new List<string>(keywords);
        }

        /// <summary>
        /// Replace a region.
        /// </summary>
        /// <param name="region">Region. Not blank.</param>
        /// <param name="text">New lines, joined by line breaks, or empty to remove the region. Not null.</param>
        /// <returns>This defect.</returns>
        /// <exception cref="ArgumentException">Region is blank.</exception>
        /// <exception cref="ArgumentNullException">Text is null.</exception>
        public ReviewDefect Edit(string region, string text)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(region);
            ArgumentNullException.ThrowIfNull(text);
            Edits[region] = text;
            return this;
        }

        /// <summary>
        /// Accept findings that name another region.
        /// </summary>
        /// <param name="region">Region. Not blank.</param>
        /// <returns>This defect.</returns>
        /// <exception cref="ArgumentException">Region is blank.</exception>
        public ReviewDefect Near(string region)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(region);
            Also.Add(region);
            return this;
        }
    }
}
