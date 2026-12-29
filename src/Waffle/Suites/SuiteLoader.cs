namespace Waffle.Suites
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Text;
    using System.Text.Encodings.Web;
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

        private const string _Embedded = "embedded";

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
        public static Task<LoadedSuites> LoadAsync(IEnumerable<ISuiteSource> sources, GeneratorRegistry generators, GraderRegistry graders, CancellationToken token)
        {
            return LoadAsync(sources, generators, graders, null, token);
        }

        // With the checkers of the run, or null for the built-in ones.
        internal static async Task<LoadedSuites> LoadAsync(IEnumerable<ISuiteSource> sources, GeneratorRegistry generators, GraderRegistry graders, CheckerRegistry? checkers, CancellationToken token)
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

            Apply(loaded, errors, new PhraseUse(generators, graders, checkers));
            loaded.Phrases = new PhraseBook(phrases);
            errors.AddRange(SuiteValidator.Validate(loaded, generators, graders));
            if (errors.Count > 0)
                throw new SuiteValidationException("Suite validation failed with " + errors.Count + " error(s):" + Environment.NewLine + "  " + String.Join(Environment.NewLine + "  ", errors));

            foreach (LoadedSuite s in loaded.Suites) loaded.Infos.Add(s.ToInfo());
            return loaded;
        }

        /// <summary>
        /// Parse suite documents from one source into the loaded set without validating. Errors are appended. Changes of built-in
        /// suites are only read. <see cref="ApplyChanges"/> applies them after the last source.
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
                    if (!String.Equals(sourceName, _Embedded, StringComparison.Ordinal)) ownPhrases = doc.Content;
                    try
                    {
                        Dictionary<string, List<string>>? lists = JsonSerializer.Deserialize(doc.Content, WaffleJsonContext.Default.DictionaryStringListString);
                        if (lists == null) throw new JsonException("phrases.json is empty.");
                        loaded.AddedPhrases.Add(sourceName, String.Equals(sourceName, _Embedded, StringComparison.Ordinal), lists);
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
                if (!String.Equals(sourceName, _Embedded, StringComparison.Ordinal) && SuiteFeatures.IsChanges(doc.Content))
                {
                    ReadChanges(new SuiteDocument { Path = path, Content = doc.Content, Source = sourceName }, loaded, errors);
                    continue;
                }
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

        /// <summary>
        /// Apply the changes that <see cref="ParseSource"/> read to the built-in suites: each changed template takes the place of the
        /// one with its id, and the hash of the suite covers the changes. It covers added entries of the phrase lists that a built-in
        /// suite uses too, and a message names them. Does nothing without changes and added entries. Errors are appended.
        /// </summary>
        /// <param name="loaded">Suites of every source. Not null.</param>
        /// <param name="errors">Errors. Not null.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static void ApplyChanges(LoadedSuites loaded, List<string> errors)
        {
            Apply(loaded, errors, null);
        }

        private static void Apply(LoadedSuites loaded, List<string> errors, PhraseUse? use)
        {
            ArgumentNullException.ThrowIfNull(loaded);
            ArgumentNullException.ThrowIfNull(errors);
            Dictionary<LoadedSuite, SortedDictionary<string, string>> texts = new Dictionary<LoadedSuite, SortedDictionary<string, string>>();
            List<LoadedSuite> builtIn = loaded.Suites.Where(s => String.Equals(s.Source, _Embedded, StringComparison.Ordinal)).ToList();
            foreach (PendingChanges pending in loaded.Pending)
            {
                SuiteChanges changes = pending.Changes;
                string where = pending.Document.Source + ": " + pending.Document.Path;
                if (changes.Changes != SuiteChanges.CurrentVersion) errors.Add(where + ": changes must be " + SuiteChanges.CurrentVersion + " (found " + changes.Changes + ").");
                if (changes.BaseVersion < 1) errors.Add(where + ": baseVersion is missing or below 1. It is the version of the built-in suite that the changes were made for.");
                if (changes.Templates.Count < 1) errors.Add(where + ": no templates.");
                LoadedSuite? suite = builtIn.FirstOrDefault(s => String.Equals(s.Suite.Id, changes.Suite, StringComparison.Ordinal));
                if (suite == null)
                {
                    errors.Add(where + ": changes the built-in suite '" + changes.Suite + "', " + (builtIn.Count < 1 ? "but the built-in suites are not loaded." : "which does not exist" + Nearest(changes.Suite, builtIn.Select(s => s.Suite.Id)) + "."));
                    continue;
                }
                if (changes.BaseVersion > 0 && changes.BaseVersion != suite.Suite.Version && !loaded.Messages.Any(m => m.Code == ReportMessageCodes.SuiteChangesVersion && m.Parameters["suite"] == suite.Suite.Id && m.Parameters["from"] == changes.BaseVersion.ToString(CultureInfo.InvariantCulture)))
                    loaded.Messages.Add(ReportMessages.SuiteChangesVersion(suite.Suite.Id, changes.BaseVersion, suite.Suite.Version));
                for (int i = 0; i < changes.Templates.Count; i++)
                {
                    CaseTemplate changed = changes.Templates[i];
                    int at = suite.Suite.Templates.FindIndex(t => t != null && String.Equals(t.Id, changed.Id, StringComparison.Ordinal));
                    if (at < 0) errors.Add(where + ": changes the test '" + changed.Id + "', which the built-in suite '" + suite.Suite.Id + "' does not have" + Nearest(changed.Id, suite.Suite.Templates.Select(t => t.Id)) + ".");
                    else if (suite.Changed.ContainsKey(changed.Id)) errors.Add(where + ": the test '" + changed.Id + "' is already changed in " + suite.PlaceOf(changed.Id) + ".");
                    else if (!String.Equals(changed.SubDimension, suite.Suite.Templates[at].SubDimension, StringComparison.Ordinal)) errors.Add(where + ": the test '" + changed.Id + "' must keep the subDimension '" + suite.Suite.Templates[at].SubDimension + "'.");
                    else
                    {
                        suite.Suite.Templates[at] = changed;
                        suite.Changed[changed.Id] = pending.Document;
                        if (!texts.TryGetValue(suite, out SortedDictionary<string, string>? own)) texts[suite] = own = new SortedDictionary<string, string>(StringComparer.Ordinal);
                        own[changed.Id] = pending.Texts[i];
                    }
                }
            }
            loaded.Pending.Clear();
            foreach (KeyValuePair<LoadedSuite, SortedDictionary<string, string>> suite in texts)
            {
                suite.Key.ChangesHash = Digest(String.Join("\n", suite.Value.Select(t => t.Key + "\n" + t.Value)));
                suite.Key.Sha256 = Digest(suite.Key.Sha256 + "\nchanges\n" + suite.Key.ChangesHash);
            }
            ApplyPhrases(loaded, builtIn, use);
        }

        // After the changes, because a changed test can use other lists than the original.
        private static void ApplyPhrases(LoadedSuites loaded, List<LoadedSuite> builtIn, PhraseUse? use)
        {
            List<string> added = loaded.AddedPhrases.Lists();
            if (added.Count < 1) return;
            use ??= new PhraseUse(null, null, null);
            foreach (LoadedSuite suite in builtIn.Where(s => s.PhrasesHash == null))
            {
                HashSet<string>? used = use.Of(suite.Suite);
                List<string> lists = used == null ? added : added.Where(used.Contains).ToList();
                if (lists.Count < 1) continue;
                suite.PhrasesHash = loaded.AddedPhrases.Hash(lists);
                suite.PhrasesSources = loaded.AddedPhrases.Sources(lists);
                suite.Sha256 = Digest(suite.Sha256 + "\nphrases\n" + suite.PhrasesHash);
                loaded.Messages.Add(ReportMessages.SuitePhrasesAdded(suite.Suite.Id, String.Join(", ", lists)));
            }
        }

        private static string Nearest(string name, IEnumerable<string> known)
        {
            string? nearest = NearestName.Find(name, known);
            return nearest == null ? "" : "; the nearest one is '" + nearest + "'";
        }

        private static void ReadChanges(SuiteDocument document, LoadedSuites loaded, List<string> errors)
        {
            string where = document.Source + ": " + document.Path;
            SuiteChanges? changes;
            try
            {
                changes = JsonSerializer.Deserialize(document.Content, WaffleJsonContext.Default.SuiteChanges);
            }
            catch (JsonException ex)
            {
                errors.Add(where + ": invalid JSON: " + DescribeJsonError(ex));
                return;
            }
            catch (Exception ex) when (ex is WaffleConfigurationException || ex is ArgumentException)
            {
                errors.Add(where + ": invalid value: " + ex.Message);
                return;
            }
            // A field of the wrong kind or a doubled one makes the texts below meaningless.
            List<string> problems = SuiteFields.Check(document.Content, true);
            foreach (string problem in problems) errors.Add(where + ": " + problem);
            if (changes != null && problems.Count < 1) loaded.Pending.Add(new PendingChanges(document, changes, Texts(document.Content)));
        }

        // Compact, in the order of the fields as given, because the order of the fields that a tool sets can matter.
        private static List<string> Texts(string content)
        {
            List<string> ret = new List<string>();
            using (JsonDocument doc = JsonText.Parse(content, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }))
            {
                foreach (JsonElement template in doc.RootElement.GetProperty("templates").EnumerateArray())
                {
                    using (MemoryStream ms = new MemoryStream())
                    {
                        using (Utf8JsonWriter writer = new Utf8JsonWriter(ms, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping })) template.WriteTo(writer);
                        ret.Add(Encoding.UTF8.GetString(ms.ToArray()));
                    }
                }
            }
            return ret;
        }

        /// <summary>
        /// SHA-256 of a text, lowercase hex.
        /// </summary>
        internal static string Digest(string text)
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
