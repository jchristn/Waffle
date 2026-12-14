namespace Waffle.Cli.Tui.Editor
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Suites;

    /// <summary>
    /// A suite folder as it would be after one file is written: the folder's documents with one path replaced, added
    /// or removed. Its name is the folder's full path, the same as <see cref="DirectorySuiteSource"/>, so loaded suites
    /// keep the source they will have once the file is saved. A folder that does not exist yet reads as empty.
    /// </summary>
    public class OverlaySuiteSource : ISuiteSource
    {
        private readonly string _Directory;
        private readonly string _Path;
        private readonly string? _Content;

        /// <inheritdoc />
        public string Name
        {
            get { return _Directory; }
        }

        /// <summary>
        /// Instantiate the source.
        /// </summary>
        /// <param name="directory">Suite folder. Not null or empty.</param>
        /// <param name="relativePath">Path of the changed file within the folder, with forward slashes. Not null or empty.</param>
        /// <param name="content">New content, or null to leave the file out.</param>
        /// <exception cref="ArgumentNullException">Directory or path is null or empty.</exception>
        public OverlaySuiteSource(string directory, string relativePath, string? content)
        {
            if (String.IsNullOrWhiteSpace(directory)) throw new ArgumentNullException(nameof(directory));
            if (String.IsNullOrWhiteSpace(relativePath)) throw new ArgumentNullException(nameof(relativePath));
            _Directory = System.IO.Path.GetFullPath(directory);
            _Path = relativePath.Replace('\\', '/');
            _Content = content;
        }

        /// <inheritdoc />
        public async Task<List<SuiteDocument>> ReadAllAsync(CancellationToken token)
        {
            List<SuiteDocument> docs = new List<SuiteDocument>();
            if (Directory.Exists(_Directory))
            {
                docs = await new DirectorySuiteSource(_Directory).ReadAllAsync(token).ConfigureAwait(false);
                docs.RemoveAll(d => String.Equals(d.Path, _Path, StringComparison.Ordinal));
            }
            if (_Content != null) docs.Add(new SuiteDocument { Path = _Path, Content = _Content, Source = Name });
            docs.Sort((a, b) => String.CompareOrdinal(a.Path, b.Path));
            return docs;
        }
    }
}
