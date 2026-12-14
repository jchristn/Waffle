namespace Waffle.Cli.Tui.Editor
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Reporting;
    using Waffle.Suites;

    /// <summary>
    /// Loads the built-in suites and the configured suite folders the way <c>waffle run --suite-dir</c> does, but
    /// collects errors instead of throwing, and can load a folder as it would be after one file is saved.
    /// </summary>
    public static class SuiteWorkspace
    {
        private static readonly object _Lock = new object();
        private static Task<List<SuiteDocument>>? _Embedded;

        /// <summary>
        /// Load the built-in suites and the folders.
        /// </summary>
        /// <param name="evaluator">Evaluator, for its generator and grader registries. Not null.</param>
        /// <param name="folders">Suite folders, full paths. Not null.</param>
        /// <param name="overlay">A folder file replaced in memory, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The load.</returns>
        /// <exception cref="ArgumentNullException">Evaluator or folders is null.</exception>
        public static async Task<WorkspaceLoad> LoadAsync(WaffleEvaluator evaluator, IEnumerable<string> folders, OverlaySuiteSource? overlay, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(evaluator);
            ArgumentNullException.ThrowIfNull(folders);
            WorkspaceLoad result = new WorkspaceLoad();
            result.Folders = folders.Where(f => !String.IsNullOrWhiteSpace(f)).Select(f => Path.GetFullPath(f)).Distinct(StringComparer.Ordinal).ToList();
            Dictionary<string, List<string>> phrases = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            List<SuiteDocument> embedded = await EmbeddedAsync(token).ConfigureAwait(false);
            SuiteLoader.ParseSource("embedded", embedded.Select(d => new SuiteDocument { Path = d.Path, Content = d.Content, Source = d.Source }).ToList(), result.Suites, phrases, result.Errors);

            List<ISuiteSource> sources = new List<ISuiteSource>();
            foreach (string folder in result.Folders)
            {
                if (overlay != null && String.Equals(overlay.Name, folder, StringComparison.Ordinal)) sources.Add(overlay);
                else sources.Add(new DirectorySuiteSource(folder));
            }
            foreach (ISuiteSource source in sources)
            {
                List<SuiteDocument> docs;
                try
                {
                    docs = await source.ReadAllAsync(token).ConfigureAwait(false);
                }
                catch (SuiteValidationException e)
                {
                    result.Errors.Add(e.Message);
                    continue;
                }
                catch (IOException e)
                {
                    result.Errors.Add(source.Name + ": " + e.Message);
                    continue;
                }
                catch (UnauthorizedAccessException e)
                {
                    result.Errors.Add(source.Name + ": " + e.Message);
                    continue;
                }
                SuiteLoader.ParseSource(source.Name, docs, result.Suites, phrases, result.Errors);
            }

            result.Suites.Phrases = new Waffle.Graders.PhraseBook(phrases);
            result.Errors.AddRange(SuiteValidator.Validate(result.Suites, evaluator.Generators, evaluator.Graders));
            foreach (LoadedSuite s in result.Suites.Suites)
                result.Suites.Infos.Add(new SuiteInfo { Id = s.Suite.Id, Version = s.Suite.Version, Sha256 = s.Sha256, Source = s.Source });
            return result;
        }

        /// <summary>
        /// The full path of a suite folder file.
        /// </summary>
        /// <param name="folder">Folder. Not null.</param>
        /// <param name="relativePath">Path within the folder. Not null.</param>
        /// <returns>Full path.</returns>
        public static string FullPath(string folder, string relativePath)
        {
            ArgumentNullException.ThrowIfNull(folder);
            ArgumentNullException.ThrowIfNull(relativePath);
            return Path.GetFullPath(Path.Combine(folder, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        }

        /// <summary>
        /// The text of a suite file: a built-in one (source <c>embedded</c>) or one in a suite folder.
        /// </summary>
        /// <param name="source">Suite source: embedded or a folder path. Not null.</param>
        /// <param name="path">Path within the source. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Text, or null when there is no such file.</returns>
        /// <exception cref="IOException">The file cannot be read.</exception>
        public static async Task<string?> SourceTextAsync(string source, string path, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(path);
            if (String.Equals(source, "embedded", StringComparison.Ordinal))
            {
                List<SuiteDocument> docs = await EmbeddedAsync(token).ConfigureAwait(false);
                SuiteDocument? doc = docs.FirstOrDefault(d => String.Equals(d.Path, path, StringComparison.Ordinal));
                return doc?.Content;
            }
            string full = FullPath(source, path);
            if (!File.Exists(full)) return null;
            return await File.ReadAllTextAsync(full, token).ConfigureAwait(false);
        }

        private static Task<List<SuiteDocument>> EmbeddedAsync(CancellationToken token)
        {
            lock (_Lock)
            {
                if (_Embedded == null || _Embedded.IsFaulted || _Embedded.IsCanceled)
                    _Embedded = new EmbeddedSuiteSource().ReadAllAsync(token);
                return _Embedded;
            }
        }
    }
}
