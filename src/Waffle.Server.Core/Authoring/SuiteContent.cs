namespace Waffle.Server.Core.Authoring
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Graders;
    using Waffle.Server.Core.Catalog;
    using Waffle.Server.Core.Models;
    using Waffle.Suites;
    using SuiteFile = Waffle.Server.Core.Models.SuiteFile;

    /// <summary>
    /// An own suite with its files. Documents that cannot be read are left out, so the others stay usable.
    /// </summary>
    internal sealed class SuiteContent
    {
        private readonly SortedDictionary<string, SuiteFile> _Files = new SortedDictionary<string, SuiteFile>(StringComparer.Ordinal);
        private List<SuiteText>? _Documents = null;

        /// <summary>
        /// Record.
        /// </summary>
        internal Suite Suite { get; }

        /// <summary>
        /// Files by path, with their content.
        /// </summary>
        internal IReadOnlyDictionary<string, SuiteFile> Files
        {
            get { return _Files; }
        }

        /// <summary>
        /// Texts by path.
        /// </summary>
        internal Dictionary<string, string> Texts
        {
            get { return _Files.ToDictionary(f => f.Key, f => f.Value.Content ?? "", StringComparer.Ordinal); }
        }

        /// <summary>
        /// Documents that can be read, in the order of their paths.
        /// </summary>
        internal IReadOnlyList<SuiteText> Documents
        {
            get { return _Documents ??= _Files.Where(f => SuiteText.IsDocument(f.Key)).Select(f => SuiteText.Parse(f.Key, f.Value.Content ?? "")).Where(d => d != null).Select(d => d!).ToList(); }
        }

        /// <summary>
        /// Whether a file is read as a suite document. Without one the suite is empty.
        /// </summary>
        internal bool HasDocuments
        {
            get { return _Files.Keys.Any(SuiteText.IsDocument); }
        }

        /// <summary>
        /// Hash of the files, as an upload of them has it.
        /// </summary>
        internal string Hash
        {
            get { return FileSet.HashOf(_Files.Select(f => new KeyValuePair<string, string>(f.Key, f.Value.Hash))); }
        }

        /// <summary>
        /// Create.
        /// </summary>
        /// <param name="suite">Record.</param>
        /// <param name="files">Files with content.</param>
        internal SuiteContent(Suite suite, IEnumerable<SuiteFile> files)
        {
            Suite = Require.NotNull(suite, nameof(suite));
            foreach (SuiteFile file in Require.NotNull(files, nameof(files))) _Files[file.Path] = file;
        }

        /// <summary>
        /// The same suite with another text in one file. Every other file is the same record.
        /// </summary>
        /// <param name="path">Path.</param>
        /// <param name="text">New text, or null to leave the file out.</param>
        /// <returns>Suite.</returns>
        internal SuiteContent With(string path, string? text)
        {
            Require.NotBlank(path, nameof(path));
            IEnumerable<SuiteFile> kept = _Files.Values.Where(f => f.Path != path);
            if (text == null) return new SuiteContent(Suite, kept);
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            return new SuiteContent(Suite, kept.Append(new SuiteFile { TenantId = Suite.TenantId, SuiteId = Suite.Id, Path = path, Hash = FileSet.HashOf(bytes), SizeBytes = bytes.LongLength, Content = text }));
        }

        /// <summary>
        /// Document of a test.
        /// </summary>
        /// <param name="testId">Test.</param>
        /// <returns>Document, or null.</returns>
        internal SuiteText? DocumentOf(string testId)
        {
            Require.NotNull(testId, nameof(testId));
            return testId.Length < 1 ? null : Documents.FirstOrDefault(d => d.Tests.Any(t => t.Id == testId));
        }

        /// <summary>
        /// Place of a test in this suite.
        /// </summary>
        /// <param name="suiteId">Id of its document.</param>
        /// <param name="path">Path of its document.</param>
        /// <param name="builtIn">Phrase lists of Waffle.</param>
        /// <returns>Place.</returns>
        internal TestPlace Place(string suiteId, string path, PhraseBook builtIn)
        {
            Require.NotNull(builtIn, nameof(builtIn));
            Dictionary<string, List<string>> phrases = builtIn.Ids.ToDictionary(i => i, builtIn.Get, StringComparer.Ordinal);
            if (_Files.TryGetValue(SuiteLoader.PhrasesFile, out SuiteFile? own))
                SuiteLoader.ParseSource("suite", new List<SuiteDocument> { new SuiteDocument { Path = own.Path, Content = own.Content ?? "" } }, new LoadedSuites(), phrases, new List<string>());
            Dictionary<string, string> fixtures = _Files.Values.Where(f => f.Path.StartsWith("fixtures/", StringComparison.Ordinal) || f.Path.Contains("/fixtures/", StringComparison.Ordinal)).ToDictionary(f => f.Path, f => f.Content ?? "", StringComparer.Ordinal);
            return new TestPlace(suiteId, path, new PhraseBook(phrases), fixtures);
        }
    }
}
