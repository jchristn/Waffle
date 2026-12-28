namespace Waffle.Server.Core.Authoring
{
    using System;
    using System.Text.Json;

    /// <summary>
    /// A template in the text of a stored suite document.
    /// </summary>
    internal sealed class StoredTest
    {
        /// <summary>
        /// Id, or empty text when it has none.
        /// </summary>
        internal string Id { get; }

        /// <summary>
        /// Place among the templates of the document, from 0.
        /// </summary>
        internal int Index { get; }

        /// <summary>
        /// The template as it is stored.
        /// </summary>
        internal JsonElement Json { get; }

        /// <summary>
        /// Whether its text has comments.
        /// </summary>
        internal bool HasComments { get; }

        /// <summary>
        /// First byte of its text.
        /// </summary>
        internal int Start { get; }

        /// <summary>
        /// First byte after its text.
        /// </summary>
        internal int End { get; }

        /// <summary>
        /// The test. When it cannot be read, only what the text says plainly.
        /// </summary>
        internal TestDefinition Definition { get; }

        /// <summary>
        /// Why it cannot be read, or null.
        /// </summary>
        internal string? Error { get; } = null;

        /// <summary>
        /// Generator, or null for a written test.
        /// </summary>
        internal string? Generator { get; }

        /// <summary>
        /// Code of <see cref="TestEditBlocks"/>, or null when it can be changed.
        /// </summary>
        internal string? EditBlock
        {
            get { return Error != null ? TestEditBlocks.Unreadable : Generator != null ? TestEditBlocks.Generated : null; }
        }

        /// <summary>
        /// Create.
        /// </summary>
        /// <param name="json">Template. It must outlive its document.</param>
        /// <param name="dimension">Dimension of the document.</param>
        /// <param name="index">Place among the templates, 0 or more.</param>
        /// <param name="start">First byte, 0 or more.</param>
        /// <param name="end">First byte after it, not before the first.</param>
        /// <param name="hasComments">Whether its text has comments.</param>
        internal StoredTest(JsonElement json, string dimension, int index, int start, int end, bool hasComments)
        {
            Require.NotNull(dimension, nameof(dimension));
            Json = json;
            Index = Require.Range(index, 0, int.MaxValue, nameof(index));
            Start = Require.Range(start, 0, int.MaxValue, nameof(start));
            End = Require.Range(end, start, int.MaxValue, nameof(end));
            HasComments = hasComments;
            Id = TestText.Plain(json, "id") ?? "";
            string? generator = TestText.Plain(json, "generator");
            Generator = string.IsNullOrEmpty(generator) ? null : generator;
            string? error;
            Definition = TestText.Read(json, dimension, out error);
            Error = error;
        }
    }
}
