namespace Waffle.Suites
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Generators;
    using Waffle.Graders;
    using Waffle.Reporting;
    using Waffle.Serialization;

    /// <summary>
    /// Reads suite documents from sources, parses suite files, fixtures, corpora and phrase lists, and validates them.
    /// Thread safe (stateless).
    /// </summary>
    public static class SuiteLoader
    {
        /// <summary>
        /// Name of the phrase list file at the root of a source.
        /// </summary>
        public const string PhrasesFile = "phrases.json";

        /// <summary>
        /// Load and validate suites from sources, in order.
        /// </summary>
        /// <param name="sources">Sources. Not null.</param>
        /// <param name="generators">Generator registry, to check generator names.</param>
        /// <param name="graders">Grader registry, to check grader types.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Loaded suites.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="SuiteValidationException">A document cannot be parsed or a suite fails validation; the message lists every error.</exception>
        public static async Task<LoadedSuites> LoadAsync(IEnumerable<ISuiteSource> sources, GeneratorRegistry generators, GraderRegistry graders, CancellationToken token)
        {
            sources = Guard.NoNulls(sources, nameof(sources));
            ArgumentNullException.ThrowIfNull(generators);
            ArgumentNullException.ThrowIfNull(graders);

            LoadedSuites loaded = new LoadedSuites();
            Dictionary<string, List<string>> phrases = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            List<string> errors = new List<string>();

            foreach (ISuiteSource source in sources)
            {
                List<SuiteDocument> docs = await source.ReadAllAsync(token).ConfigureAwait(false);
                ParseSource(source.Name, docs, loaded, phrases, errors);
            }

            loaded.Phrases = new PhraseBook(phrases);
            errors.AddRange(SuiteValidator.Validate(loaded, generators, graders));
            if (errors.Count > 0)
                throw new SuiteValidationException("Suite validation failed with " + errors.Count + " error(s):" + Environment.NewLine + "  " + String.Join(Environment.NewLine + "  ", errors));

            foreach (LoadedSuite s in loaded.Suites)
                loaded.Infos.Add(new SuiteInfo { Id = s.Suite.Id, Version = s.Suite.Version, Sha256 = s.Sha256, Source = s.Source });
            return loaded;
        }

        /// <summary>
        /// Parse suite documents from one source into the loaded set without validating. Errors are appended.
        /// </summary>
        /// <param name="sourceName">Source name.</param>
        /// <param name="docs">Documents.</param>
        /// <param name="loaded">Target.</param>
        /// <param name="phrases">Phrase lists to extend.</param>
        /// <param name="errors">Errors.</param>
        public static void ParseSource(string sourceName, List<SuiteDocument> docs, LoadedSuites loaded, Dictionary<string, List<string>> phrases, List<string> errors)
        {
            ArgumentNullException.ThrowIfNull(sourceName);
            Guard.NoNulls(docs, nameof(docs));
            ArgumentNullException.ThrowIfNull(loaded);
            Guard.NoNullValues(phrases, nameof(phrases));
            ArgumentNullException.ThrowIfNull(errors);

            Dictionary<string, string> fixtures = new Dictionary<string, string>(StringComparer.Ordinal);
            List<SuiteDocument> suiteDocs = new List<SuiteDocument>();
            string? ownPhrases = null;
            foreach (SuiteDocument doc in docs)
            {
                string path = doc.Path.Replace('\\', '/');
                if (String.Equals(path, PhrasesFile, StringComparison.Ordinal))
                {
                    // The phrase lists of an own suite decide how its tests are scored, so a change of them is a change of its suites.
                    // The built-in ones raise the versions of the suites that use them.
                    if (!String.Equals(sourceName, "embedded", StringComparison.Ordinal)) ownPhrases = doc.Content;
                    try
                    {
                        Dictionary<string, List<string>>? lists = JsonSerializer.Deserialize(doc.Content, WaffleJsonContext.Default.DictionaryStringListString);
                        if (lists == null) throw new JsonException("phrases.json is empty.");
                        foreach (KeyValuePair<string, List<string>> kvp in lists)
                        {
                            List<string>? existing;
                            if (!phrases.TryGetValue(kvp.Key, out existing))
                            {
                                existing = new List<string>();
                                phrases[kvp.Key] = existing;
                            }
                            foreach (string entry in kvp.Value ?? new List<string>())
                                if (!existing.Contains(entry)) existing.Add(entry);
                        }
                    }
                    catch (JsonException ex)
                    {
                        errors.Add(sourceName + ": " + path + ": invalid JSON: " + DescribeJsonError(ex));
                    }
                }
                else if (path.StartsWith("corpora/", StringComparison.Ordinal))
                {
                    loaded.Corpora[path] = doc.Content;
                }
                else if (path.Contains("/fixtures/", StringComparison.Ordinal) || path.StartsWith("fixtures/", StringComparison.Ordinal))
                {
                    fixtures[path] = doc.Content;
                }
                else
                {
                    suiteDocs.Add(doc);
                }
            }

            foreach (SuiteDocument doc in suiteDocs)
            {
                string path = doc.Path.Replace('\\', '/');
                SuiteFile? suite = null;
                try
                {
                    suite = JsonSerializer.Deserialize(doc.Content, WaffleJsonContext.Default.SuiteFile);
                }
                catch (JsonException ex)
                {
                    errors.Add(sourceName + ": " + path + ": invalid JSON: " + DescribeJsonError(ex));
                    continue;
                }
                catch (Exception ex) when (ex is WaffleConfigurationException || ex is ArgumentException)
                {
                    // A property setter refused the value, for example a line number below 1.
                    errors.Add(sourceName + ": " + path + ": invalid value: " + ex.Message);
                    continue;
                }
                if (suite == null)
                {
                    errors.Add(sourceName + ": " + path + ": empty suite file.");
                    continue;
                }
                foreach (string problem in SuiteFields.Check(doc.Content)) errors.Add(sourceName + ": " + path + ": " + problem);

                LoadedSuite ls = new LoadedSuite();
                ls.Suite = suite;
                ls.Path = path;
                ls.Source = sourceName;
                ls.Fixtures = fixtures;
                ls.Sha256 = Hash(path, doc.Content, fixtures);
                if (ownPhrases != null) ls.Sha256 = Digest(ls.Sha256 + "\n" + PhrasesFile + "\n" + Normalize(ownPhrases));
                loaded.Suites.Add(ls);
            }
        }

        /// <summary>
        /// SHA-256 over the normalized suite file (line endings as LF) and the fixtures in its folder, lowercase hex.
        /// Stable across platforms.
        /// </summary>
        /// <param name="suitePath">Suite path within its source.</param>
        /// <param name="content">Suite file content.</param>
        /// <param name="fixtures">Fixtures of the source.</param>
        /// <returns>Hash.</returns>
        public static string Hash(string suitePath, string content, Dictionary<string, string> fixtures)
        {
            ArgumentNullException.ThrowIfNull(suitePath);
            ArgumentNullException.ThrowIfNull(content);
            Guard.NoNullValues(fixtures, nameof(fixtures));
            string folder = FolderOf(suitePath);
            StringBuilder sb = new StringBuilder();
            sb.Append(Normalize(content));
            foreach (string key in fixtures.Keys.Where(k => folder.Length == 0 || k.StartsWith(folder + "/", StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal))
            {
                sb.Append('\n').Append(key).Append('\n').Append(Normalize(fixtures[key]));
            }
            return Digest(sb.ToString());
        }

        private static string Digest(string text)
        {
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
        }

        /// <summary>
        /// Folder part of a forward-slash path, or empty.
        /// </summary>
        /// <param name="path">Path.</param>
        /// <returns>Folder.</returns>
        public static string FolderOf(string path)
        {
            ArgumentNullException.ThrowIfNull(path);
            int idx = path.LastIndexOf('/');
            return idx < 0 ? "" : path.Substring(0, idx);
        }

        /// <summary>
        /// Resolve a fixture path relative to the suite file. Returns null when it escapes the suite folder or is rooted.
        /// </summary>
        /// <param name="suitePath">Suite path within its source.</param>
        /// <param name="fixture">Relative fixture path.</param>
        /// <returns>Resolved path or null.</returns>
        public static string? ResolveFixture(string suitePath, string fixture)
        {
            ArgumentNullException.ThrowIfNull(suitePath);
            ArgumentNullException.ThrowIfNull(fixture);
            if (String.IsNullOrWhiteSpace(fixture)) return null;
            string f = fixture.Replace('\\', '/');
            if (f.StartsWith("/", StringComparison.Ordinal) || f.Contains(':', StringComparison.Ordinal)) return null;
            List<string> parts = new List<string>();
            foreach (string seg in f.Split('/'))
            {
                if (seg.Length == 0 || seg == ".") continue;
                if (seg == "..") return null;
                parts.Add(seg);
            }
            if (parts.Count < 1) return null;
            string folder = FolderOf(suitePath);
            return (folder.Length > 0 ? folder + "/" : "") + String.Join("/", parts);
        }

        private static string Normalize(string content)
        {
            string s = content ?? "";
            if (s.Length > 0 && s[0] == '﻿') s = s.Substring(1);
            return s.Replace("\r\n", "\n").Replace('\r', '\n');
        }

        /// <summary>
        /// A JSON error in words a suite author can act on: a value of the wrong type names the field and the JSON type
        /// it needs instead of a .NET type, and says that placeholders work only in text fields.
        /// </summary>
        /// <param name="ex">Exception. Not null.</param>
        /// <returns>Message.</returns>
        public static string DescribeJsonError(JsonException ex)
        {
            ArgumentNullException.ThrowIfNull(ex);
            string message = ex.Message;
            int i = message.IndexOf("could not be converted to ", StringComparison.Ordinal);
            if (i < 0 || String.IsNullOrEmpty(ex.Path)) return message;
            string target = message.Substring(i);
            string kind;
            if (target.Contains("Double", StringComparison.Ordinal) || target.Contains("Int32", StringComparison.Ordinal) || target.Contains("Int64", StringComparison.Ordinal) || target.Contains("Decimal", StringComparison.Ordinal)) kind = "a number";
            else if (target.Contains("Boolean", StringComparison.Ordinal)) kind = "true or false";
            else if (target.Contains("List", StringComparison.Ordinal)) kind = "an array";
            else if (target.Contains("Dictionary", StringComparison.Ordinal)) kind = "an object";
            else if (target.Contains("System.String", StringComparison.Ordinal)) kind = "a string";
            else kind = "an object";
            string ret = "the value at " + ex.Path + " must be " + kind;
            if (kind == "a number" || kind == "true or false")
                ret += " (placeholders such as {{n}} work only in text fields; numeric check fields take literal values, so use a generator for counts that vary)";
            if (ex.LineNumber != null) ret += " (line " + (ex.LineNumber.Value + 1) + ")";
            return ret + ".";
        }
    }
}
