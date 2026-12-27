namespace Test.Shared.Compat
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Waffle.Suites;

    /// <summary>
    /// The built-in suites as they were in 0.1.0: a file in Data/suites-0.1.0 replaces the built-in file with the same
    /// path. The generators are the current ones, so a comparison still finds a changed case. When a suite file changes
    /// for the first time after 0.1.0, put its old text there.
    /// </summary>
    public sealed class CompatSuiteSource : ISuiteSource
    {
        private readonly EmbeddedSuiteSource _Current = new EmbeddedSuiteSource();

        /// <inheritdoc />
        public string Name
        {
            get { return _Current.Name; }
        }

        /// <inheritdoc />
        public async Task<List<SuiteDocument>> ReadAllAsync(CancellationToken token)
        {
            List<SuiteDocument> docs = await _Current.ReadAllAsync(token).ConfigureAwait(false);
            string root = RepoPaths.FindRoot() ?? throw new InvalidOperationException("Repository root not found.");
            string folder = Path.Combine(root, "src", "Test.Shared", "Data", "suites-0.1.0");
            foreach (string file in Directory.GetFiles(folder, "*.json", SearchOption.AllDirectories))
            {
                string path = Path.GetRelativePath(folder, file).Replace('\\', '/');
                SuiteDocument doc = docs.Find(d => d.Path == path) ?? throw new InvalidOperationException("There is no built-in suite file " + path + " to replace.");
                doc.Content = await File.ReadAllTextAsync(file, token).ConfigureAwait(false);
            }
            return docs;
        }
    }
}
