namespace Waffle.Generators.Review
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A task a change was written for, with the change in one or more languages. Treat it as read only.
    /// </summary>
    public class ReviewScenario
    {
        /// <summary>
        /// Id, unique among the scenarios.
        /// </summary>
        public string Id { get; }

        /// <summary>
        /// What the change was asked to do. Holds $names$; $bad$ becomes the way the language reports a bad argument.
        /// </summary>
        public string Request { get; }

        /// <summary>
        /// What the changelog says about the change, after the name of the function and its file. True and complete, because a
        /// reviewer may report an entry that says too little. Holds the same names as the request.
        /// </summary>
        public string Note { get; }

        /// <summary>
        /// Names the function may have, as words, for example "list $nouns$ page".
        /// </summary>
        public IReadOnlyList<string> Names { get; }

        /// <summary>
        /// Values of the numbers in the change, by name.
        /// </summary>
        public Dictionary<string, int[]> Numbers { get; } = new Dictionary<string, int[]>(StringComparer.Ordinal);

        /// <summary>
        /// Words that a case picks, by their names in the texts.
        /// </summary>
        public Dictionary<string, string[]> Words { get; } = new Dictionary<string, string[]>(StringComparer.Ordinal);

        /// <summary>
        /// The change in each language.
        /// </summary>
        public List<ReviewSnippet> Snippets { get; } = new List<ReviewSnippet>();

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="id">Id. Not blank.</param>
        /// <param name="request">Request. Not blank.</param>
        /// <param name="note">Changelog text. Not blank.</param>
        /// <param name="names">Function names as words. At least one.</param>
        /// <exception cref="ArgumentException">An argument is blank, or there are no names.</exception>
        public ReviewScenario(string id, string request, string note, params string[] names)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            ArgumentException.ThrowIfNullOrWhiteSpace(request);
            ArgumentException.ThrowIfNullOrWhiteSpace(note);
            Guard.NoNulls(names, nameof(names));
            if (names.Length < 1) throw new ArgumentException("A scenario needs function names.", nameof(names));
            Id = id;
            Request = request;
            Note = note;
            Names = new List<string>(names);
        }

        /// <summary>
        /// Add a number.
        /// </summary>
        /// <param name="name">Name. Not blank.</param>
        /// <param name="values">Values. At least one.</param>
        /// <returns>This scenario.</returns>
        /// <exception cref="ArgumentException">Name is blank, or there are no values.</exception>
        public ReviewScenario Number(string name, params int[] values)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            ArgumentNullException.ThrowIfNull(values);
            if (values.Length < 1) throw new ArgumentException("A number needs values.", nameof(values));
            Numbers[name] = values;
            return this;
        }

        /// <summary>
        /// Adds a word that a case picks from several.
        /// </summary>
        /// <param name="name">Name in the texts, without the dollar signs.</param>
        /// <param name="values">Words to choose from. At least one.</param>
        /// <returns>This scenario.</returns>
        public ReviewScenario Word(string name, params string[] values)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            Guard.NoNulls(values, nameof(values));
            if (values.Length < 1) throw new ArgumentException("A word needs values.", nameof(values));
            Words[name] = values;
            return this;
        }

        /// <summary>
        /// Add the change in a language.
        /// </summary>
        /// <param name="snippet">Snippet. Not null.</param>
        /// <returns>This scenario.</returns>
        /// <exception cref="ArgumentNullException">Snippet is null.</exception>
        public ReviewScenario In(ReviewSnippet snippet)
        {
            ArgumentNullException.ThrowIfNull(snippet);
            Snippets.Add(snippet);
            return this;
        }
    }
}
