namespace Waffle.Server.Core.Authoring
{
    using System;
    using System.Text;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using Waffle.Server.Core.Catalog;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// A test where it is stored: in an own suite, or among those that ship with Waffle with the change of a tenant.
    /// </summary>
    internal sealed class TestSpot
    {
        /// <summary>
        /// Stored suite.
        /// </summary>
        internal Suite Suite { get; }

        /// <summary>
        /// Document of the suite that has the test. For a test that ships with Waffle, the original one.
        /// </summary>
        internal SuiteText Document { get; }

        /// <summary>
        /// The test as it is now.
        /// </summary>
        internal StoredTest Test { get; }

        /// <summary>
        /// The test as it shipped. The same as <see cref="Test"/> for an own test.
        /// </summary>
        internal StoredTest Original { get; }

        /// <summary>
        /// The change of the tenant, or null.
        /// </summary>
        internal StoredTestChange? Change { get; }

        /// <summary>
        /// Why the change cannot be used any more, or null.
        /// </summary>
        internal string? Problem { get; }

        /// <summary>
        /// Phrase lists and stored files around it.
        /// </summary>
        internal TestPlace Place { get; }

        /// <summary>
        /// Hash of the test. Every change of it gives another one.
        /// </summary>
        internal string Hash { get; }

        /// <summary>
        /// Whether it ships with Waffle.
        /// </summary>
        internal bool BuiltIn
        {
            get { return Suite.BuiltIn; }
        }

        /// <summary>
        /// Create.
        /// </summary>
        /// <param name="suite">Suite.</param>
        /// <param name="document">Document.</param>
        /// <param name="original">Test in the document.</param>
        /// <param name="place">Where it is.</param>
        /// <param name="change">Change with its text, or null.</param>
        /// <param name="problem">Why the change cannot be used, or null.</param>
        internal TestSpot(Suite suite, SuiteText document, StoredTest original, TestPlace place, StoredTestChange? change = null, string? problem = null)
        {
            Suite = Require.NotNull(suite, nameof(suite));
            Document = Require.NotNull(document, nameof(document));
            Original = Require.NotNull(original, nameof(original));
            Place = Require.NotNull(place, nameof(place));
            Change = change;
            Problem = problem;
            Test = change == null ? original : Read(change.Template ?? throw new InvalidOperationException("The change of " + change.TestId + " was read without its text."), document.Dimension);
            Hash = change == null ? HashOf(original.Json.GetRawText()) : change.Hash;
        }

        /// <summary>
        /// Hash of the text of a test.
        /// </summary>
        /// <param name="json">Text.</param>
        /// <returns>Hash.</returns>
        internal static string HashOf(string json)
        {
            return FileSet.HashOf(Encoding.UTF8.GetBytes(Require.NotNull(json, nameof(json))));
        }

        /// <summary>
        /// The test as an object that can be changed.
        /// </summary>
        /// <returns>Copy.</returns>
        /// <exception cref="ServerException"><c>invalidState</c>: its text cannot be read.</exception>
        internal JsonObject Json()
        {
            if (Test.Error != null || Test.Json.ValueKind != JsonValueKind.Object) throw ServerException.InvalidState(TestEditBlocks.Unreadable, "The stored text of this test cannot be read, so it can only be deleted: " + Test.Error);
            return TestText.Plain(Test.Json);
        }

        private static StoredTest Read(string text, string dimension)
        {
            using JsonDocument document = JsonDocument.Parse(text);
            return new StoredTest(document.RootElement.Clone(), dimension, 0, 0, 0, false);
        }
    }
}
