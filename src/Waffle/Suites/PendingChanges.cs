namespace Waffle.Suites
{
    using System.Collections.Generic;

    /// <summary>
    /// A document with changes that was read but not applied yet.
    /// </summary>
    internal sealed class PendingChanges
    {
        /// <summary>
        /// The document, with the name of its source.
        /// </summary>
        internal SuiteDocument Document { get; }

        /// <summary>
        /// Its content.
        /// </summary>
        internal SuiteChanges Changes { get; }

        /// <summary>
        /// The text of each template in the order of the document, without comments and formatting.
        /// </summary>
        internal IReadOnlyList<string> Texts { get; }

        internal PendingChanges(SuiteDocument document, SuiteChanges changes, IReadOnlyList<string> texts)
        {
            Document = Guard.NotNull(document, nameof(document));
            Changes = Guard.NotNull(changes, nameof(changes));
            Texts = Guard.NotNull(texts, nameof(texts));
        }
    }
}
