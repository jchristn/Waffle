namespace Waffle.Suites
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Reflection;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;

    /// <summary>
    /// The built-in suites, embedded into the library at build time. Thread safe.
    /// </summary>
    public class EmbeddedSuiteSource : ISuiteSource
    {
        private const string _Prefix = "waffle-suites/";

        /// <inheritdoc />
        public string Name
        {
            get { return "embedded"; }
        }

        /// <inheritdoc />
        public async Task<List<SuiteDocument>> ReadAllAsync(CancellationToken token)
        {
            Assembly asm = typeof(EmbeddedSuiteSource).Assembly;
            List<SuiteDocument> docs = new List<SuiteDocument>();
            foreach (string name in asm.GetManifestResourceNames())
            {
                token.ThrowIfCancellationRequested();
                if (!name.StartsWith(_Prefix, StringComparison.Ordinal)) continue;
                using (Stream? stream = asm.GetManifestResourceStream(name))
                {
                    if (stream == null) throw new SuiteValidationException("Embedded suite resource '" + name + "' could not be opened.");
                    using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                    {
                        string content = await reader.ReadToEndAsync(token).ConfigureAwait(false);
                        docs.Add(new SuiteDocument { Path = name.Substring(_Prefix.Length).Replace('\\', '/'), Content = content, Source = Name });
                    }
                }
            }
            docs.Sort((a, b) => String.CompareOrdinal(a.Path, b.Path));
            return docs;
        }
    }
}
