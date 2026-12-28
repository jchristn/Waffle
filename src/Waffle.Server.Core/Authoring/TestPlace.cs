namespace Waffle.Server.Core.Authoring
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using Waffle.Graders;
    using Waffle.Suites;

    /// <summary>
    /// Where a test is, with the phrase lists and files it can use there.
    /// </summary>
    internal sealed class TestPlace
    {
        /// <summary>
        /// Id of the suite document.
        /// </summary>
        internal string SuiteId { get; }

        /// <summary>
        /// Path of the suite document.
        /// </summary>
        internal string Path { get; }

        /// <summary>
        /// Phrase lists of Waffle with those of the suite.
        /// </summary>
        internal PhraseBook Phrases { get; }

        /// <summary>
        /// Fixtures of the suite by path.
        /// </summary>
        internal IReadOnlyDictionary<string, string> Fixtures { get; }

        /// <summary>
        /// Create.
        /// </summary>
        /// <param name="suiteId">Id of the suite document.</param>
        /// <param name="path">Its path.</param>
        /// <param name="phrases">Phrase lists.</param>
        /// <param name="fixtures">Fixtures by path.</param>
        internal TestPlace(string suiteId, string path, PhraseBook phrases, IReadOnlyDictionary<string, string> fixtures)
        {
            SuiteId = Require.NotBlank(suiteId, nameof(suiteId));
            Path = Require.NotBlank(path, nameof(path));
            Phrases = Require.NotNull(phrases, nameof(phrases));
            Fixtures = Require.NotNull(fixtures, nameof(fixtures));
        }

        /// <summary>
        /// Files of a fixture.
        /// </summary>
        /// <param name="fixture">Path as a test names it, or null.</param>
        /// <returns>Texts by path, or null when it does not exist or is no map of texts.</returns>
        internal Dictionary<string, string>? Fixture(string? fixture)
        {
            string? path = String.IsNullOrEmpty(fixture) ? null : SuiteLoader.ResolveFixture(Path, fixture);
            if (path == null || !Fixtures.TryGetValue(path, out string? content)) return null;
            try
            {
                Dictionary<string, string>? ret = JsonSerializer.Deserialize<Dictionary<string, string>>(content, new JsonSerializerOptions { AllowTrailingCommas = true, ReadCommentHandling = JsonCommentHandling.Skip });
                return ret == null || ret.Values.Any(v => v == null) ? null : ret;
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }
}
