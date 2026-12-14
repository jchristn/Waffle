namespace Waffle.Suites
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;

    /// <summary>
    /// Suites read from a folder laid out like the built-in suites folder: one folder per dimension, fixtures under a
    /// fixtures folder, an optional phrases.json at the root. Thread safe.
    /// </summary>
    public class DirectorySuiteSource : ISuiteSource
    {
        private readonly string _Directory;

        /// <inheritdoc />
        public string Name
        {
            get { return _Directory; }
        }

        /// <summary>
        /// Instantiate the source.
        /// </summary>
        /// <param name="directory">Folder path. Not null or empty.</param>
        /// <exception cref="ArgumentNullException">Directory is null or empty.</exception>
        public DirectorySuiteSource(string directory)
        {
            if (String.IsNullOrWhiteSpace(directory)) throw new ArgumentNullException(nameof(directory));
            _Directory = Path.GetFullPath(directory);
        }

        /// <inheritdoc />
        public async Task<List<SuiteDocument>> ReadAllAsync(CancellationToken token)
        {
            if (!Directory.Exists(_Directory)) throw new SuiteValidationException("Suite folder '" + _Directory + "' does not exist.");
            List<SuiteDocument> docs = new List<SuiteDocument>();
            foreach (string file in Directory.EnumerateFiles(_Directory, "*.json", SearchOption.AllDirectories))
            {
                token.ThrowIfCancellationRequested();
                string rel = Path.GetRelativePath(_Directory, file).Replace('\\', '/');
                string content = await File.ReadAllTextAsync(file, Encoding.UTF8, token).ConfigureAwait(false);
                docs.Add(new SuiteDocument { Path = rel, Content = content, Source = Name });
            }
            docs.Sort((a, b) => String.CompareOrdinal(a.Path, b.Path));
            return docs;
        }
    }
}
