namespace Waffle.Generators.Review
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A correct change in one language and the defects that can be seeded into it. Treat it as read only.
    /// <para>Each source line is "mark|text". The mark is a space for a line that stays, "+" or "+region" for an added
    /// line, "-" for a removed one, and "~" (with no text) for a place where helper functions may go. Names between
    /// dollar signs, such as $fn$, are filled in per case.</para>
    /// </summary>
    public class ReviewSnippet
    {
        /// <summary>
        /// Language.
        /// </summary>
        public ReviewLanguageEnum Language { get; }

        /// <summary>
        /// Path of the file. May hold $names$.
        /// </summary>
        public string Path { get; }

        /// <summary>
        /// The function as the request names it, for example $fn$(items, number, size).
        /// </summary>
        public string Signature { get; }

        /// <summary>
        /// Marked source.
        /// </summary>
        public string Source { get; }

        /// <summary>
        /// Defects that can be seeded.
        /// </summary>
        public IReadOnlyList<ReviewDefect> Defects { get; }

        /// <summary>
        /// Path of a second file, which the change does not touch but has to fit. Null for none.
        /// </summary>
        public string? ShownPath { get; private set; } = null;

        /// <summary>
        /// Marked source of the second file. Null for none.
        /// </summary>
        public string? ShownSource { get; private set; } = null;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="language">Language.</param>
        /// <param name="path">Path. Not blank.</param>
        /// <param name="signature">Signature. Not blank.</param>
        /// <param name="source">Marked source. Not blank.</param>
        /// <param name="defects">Defects. At least one.</param>
        /// <exception cref="ArgumentException">An argument is blank, or there are no defects.</exception>
        public ReviewSnippet(ReviewLanguageEnum language, string path, string signature, string source, params ReviewDefect[] defects)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            ArgumentException.ThrowIfNullOrWhiteSpace(signature);
            ArgumentException.ThrowIfNullOrWhiteSpace(source);
            Guard.NoNulls(defects, nameof(defects));
            Guard.Defined(language, nameof(language));
            if (defects.Length < 1) throw new ArgumentException("A snippet needs defects.", nameof(defects));
            Language = language;
            Path = path;
            Signature = signature;
            Source = source.Replace("\r\n", "\n", StringComparison.Ordinal);
            Defects = new List<ReviewDefect>(defects);
        }

        /// <summary>
        /// Shows a second file that the change does not touch.
        /// </summary>
        /// <param name="path">Path. Not blank.</param>
        /// <param name="source">Marked source. Not blank.</param>
        /// <returns>This snippet.</returns>
        /// <exception cref="ArgumentException">An argument is blank.</exception>
        public ReviewSnippet With(string path, string source)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            ArgumentException.ThrowIfNullOrWhiteSpace(source);
            ShownPath = path;
            ShownSource = source.Replace("\r\n", "\n", StringComparison.Ordinal);
            return this;
        }
    }
}
