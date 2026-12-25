namespace Test.Shared.Core
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.RegularExpressions;
    using System.Threading.Tasks;
    using Touchstone.Core;

    /// <summary>
    /// Source guards: style rules checked by scanning the repository. Skipped when the repository is not found.
    /// </summary>
    public static class SourceGuardTests
    {
        private const string _Suite = "SourceGuards";
        private static readonly string[] _Libraries = new string[] { "Waffle", "Waffle.Runner", "Waffle.Server.Core", "Waffle.Server" };

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            string? root = RepoPaths.FindRoot();
            string? skip = root == null ? "repository not found next to the test binary" : null;
            return new TestSuiteDescriptor(_Suite, "Source guards", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "NoVar", "No var declarations in C# sources", ct =>
                {
                    Regex v = new Regex(@"(^|[\s(;{])var\s+[A-Za-z_@(]", RegexOptions.Compiled);
                    Scan(root!, "*.cs", (file, line, text) => v.IsMatch(StripStrings(text)) ? "var" : null);
                    return Task.CompletedTask;
                }, null, skip),
                new TestCaseDescriptor(_Suite, "NoConsoleInLibrary", "No Console calls in the libraries", ct =>
                {
                    // Only the entry point of a program may name the console; it hands it on as a writer.
                    foreach (string library in _Libraries) Scan(Path.Combine(root!, "src", library), "*.cs", (file, line, text) => Path.GetFileName(file) != "Program.cs" && text.Contains("Console.", StringComparison.Ordinal) && !text.TrimStart().StartsWith("///", StringComparison.Ordinal) ? "Console" : null);
                    return Task.CompletedTask;
                }, null, skip),
                new TestCaseDescriptor(_Suite, "NoEmDash", "No U+2014 in any tracked text file", ct =>
                {
                    List<string> bad = new List<string>();
                    foreach (string file in TextFiles(root!))
                    {
                        if (File.ReadAllText(file).Contains((char)0x2014)) bad.Add(Path.GetRelativePath(root!, file));
                    }
                    if (bad.Count > 0) throw new InvalidOperationException("U+2014 found in: " + String.Join(", ", bad.Take(20)));
                    return Task.CompletedTask;
                }, null, skip),
                new TestCaseDescriptor(_Suite, "OneTypePerFile", "At most one top-level class, interface or enum per file", ct =>
                {
                    Regex type = new Regex(@"^    (public|internal)\s+(static\s+|sealed\s+|abstract\s+|partial\s+)*(class|interface|enum|struct|record)\s+\w+", RegexOptions.Compiled);
                    List<string> bad = new List<string>();
                    foreach (string file in SourceFiles(root!, "*.cs"))
                    {
                        int n = File.ReadAllLines(file).Count(l => type.IsMatch(l));
                        if (n > 1) bad.Add(Path.GetRelativePath(root!, file) + " (" + n + ")");
                    }
                    if (bad.Count > 0) throw new InvalidOperationException("Files with more than one type: " + String.Join(", ", bad.Take(20)));
                    return Task.CompletedTask;
                }, null, skip),
                new TestCaseDescriptor(_Suite, "UsingsInsideNamespace", "Using directives are inside the namespace", ct =>
                {
                    List<string> bad = new List<string>();
                    foreach (string file in SourceFiles(root!, "*.cs"))
                    {
                        foreach (string line in File.ReadAllLines(file))
                        {
                            if (line.StartsWith("namespace", StringComparison.Ordinal)) break;
                            if (line.StartsWith("using ", StringComparison.Ordinal)) { bad.Add(Path.GetRelativePath(root!, file)); break; }
                        }
                    }
                    if (bad.Count > 0) throw new InvalidOperationException("Usings outside the namespace: " + String.Join(", ", bad.Take(20)));
                    return Task.CompletedTask;
                }, null, skip),
                new TestCaseDescriptor(_Suite, "GuardedProperties", "Every property in the libraries checks for null and range", ct =>
                {
                    List<string> found = _Libraries.SelectMany(l => UnguardedProperties(Path.Combine(root!, "src", l)).Select(f => l + "/" + f)).OrderBy(f => f, StringComparer.Ordinal).ToList();
                    if (found.Count > 0) throw new InvalidOperationException("Use a backing field with a null, range or clamp check (Guard): " + String.Join(", ", found.Take(20)));
                    return Task.CompletedTask;
                }, null, skip),
                new TestCaseDescriptor(_Suite, "TelemetryIsWriteOnly", "Generation, grading and scoring never refer to telemetry", ct =>
                {
                    // The strings show that the search finds each way to refer to it.
                    foreach (string s in new string[] { "using Waffle.Telemetry;", "Waffle.Telemetry.TelemetryScope.Current", "Telemetry.TelemetryScope x", "TelemetryRecorder r;", "TraceReader.Open(p)" })
                        if (!RefersToTelemetry(s)) throw new InvalidOperationException("The search does not find: " + s);
                    if (RefersToTelemetry("// Telemetry is recorded elsewhere.")) throw new InvalidOperationException("The search finds comments.");
                    foreach (string folder in new string[] { "Cases", "Catalog", "Comparison", "Generators", "Graders", "Hashing", "Scoring", "Suites" })
                        Scan(Path.Combine(root!, "src", "Waffle", folder), "*.cs", (file, line, text) => RefersToTelemetry(text) ? "telemetry in " + folder : null);
                    return Task.CompletedTask;
                }, null, skip),
                new TestCaseDescriptor(_Suite, "NoGetHashCodeForSeeds", "Generators and hashing never use string.GetHashCode", ct =>
                {
                    Scan(Path.Combine(root!, "src", "Waffle"), "*.cs", (file, line, text) => text.Contains(".GetHashCode()", StringComparison.Ordinal) ? "GetHashCode" : null);
                    return Task.CompletedTask;
                }, null, skip)
            });
        }

        private static bool RefersToTelemetry(string line)
        {
            return Regex.IsMatch(StripStrings(line), @"\bTelemetry\w*\.|\.Telemetry\b|\bTelemetry[A-Z]\w*|\w+Telemetry\b|\bTrace(Reader|Summary|Filter|Validator|Summarizer)\b|\bWaffleDiagnostics\b", RegexOptions.CultureInvariant);
        }

        private static HashSet<string> UnguardedProperties(string dir)
        {
            // Numbers need a range and non-nullable references need a null check. Booleans, dates, enums and optional
            // references have no invalid value that a setter could catch. A number that may be anything, such as an exit
            // code, says "Any value is valid." in its documentation.
            Regex property = new Regex(@"^\s+(?:public|internal|protected)(?: static| virtual| override| required)* ([\w<>?,\. \[\]]+?) (\w+) \{ get; set; \}", RegexOptions.CultureInvariant);
            string[] numbers = new string[] { "int", "long", "double", "decimal", "float", "short", "byte", "TimeSpan" };
            HashSet<string> ret = new HashSet<string>(StringComparer.Ordinal);
            foreach (string file in Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories))
            {
                string rel = Path.GetRelativePath(dir, file).Replace('\\', '/');
                if (rel.StartsWith("bin/", StringComparison.Ordinal) || rel.StartsWith("obj/", StringComparison.Ordinal)) continue;
                string docs = "";
                foreach (string line in File.ReadAllLines(file))
                {
                    if (line.TrimStart().StartsWith("///", StringComparison.Ordinal))
                    {
                        docs += line;
                        continue;
                    }
                    bool anyValue = docs.Contains("Any value is valid.", StringComparison.Ordinal);
                    docs = "";
                    Match m = property.Match(line);
                    if (!m.Success || anyValue) continue;
                    string type = m.Groups[1].Value;
                    bool number = numbers.Contains(type.TrimEnd('?'));
                    if (!number && (type.EndsWith('?') || type == "bool" || type == "DateTime" || type.EndsWith("Enum", StringComparison.Ordinal))) continue;
                    ret.Add(rel + ":" + m.Groups[2].Value);
                }
            }
            return ret;
        }

        private static IEnumerable<string> SourceFiles(string root, string pattern)
        {
            string src = Path.Combine(root, "src");
            return Directory.EnumerateFiles(src, pattern, SearchOption.AllDirectories)
                .Where(f => !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                    && !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal));
        }

        private static IEnumerable<string> TextFiles(string root)
        {
            string[] ext = new[] { ".cs", ".md", ".json", ".yaml", ".yml", ".csproj", ".props", ".sln", ".txt" };
            return Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
                .Where(f => ext.Contains(Path.GetExtension(f).ToLowerInvariant()))
                .Where(f =>
                {
                    string rel = Path.GetRelativePath(root, f).Replace('\\', '/');
                    return !rel.Contains("/bin/", StringComparison.Ordinal) && !rel.Contains("/obj/", StringComparison.Ordinal)
                        && !rel.StartsWith(".git/", StringComparison.Ordinal) && !rel.StartsWith(".claude/", StringComparison.Ordinal) && !rel.Contains("node_modules/", StringComparison.Ordinal) && !rel.StartsWith("results/", StringComparison.Ordinal) && !rel.StartsWith(".run/", StringComparison.Ordinal);
                });
        }

        private static void Scan(string dir, string pattern, Func<string, int, string, string?> check)
        {
            List<string> bad = new List<string>();
            IEnumerable<string> files = Directory.EnumerateFiles(dir, pattern, SearchOption.AllDirectories)
                .Where(f => !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                    && !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal));
            foreach (string file in files)
            {
                string[] lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    string? hit = check(file, i + 1, lines[i]);
                    if (hit != null) bad.Add(Path.GetFileName(file) + ":" + (i + 1) + " " + hit);
                }
            }
            if (bad.Count > 0) throw new InvalidOperationException(bad.Count + " violation(s): " + String.Join("; ", bad.Take(20)));
        }

        private static string StripStrings(string line)
        {
            string s = Regex.Replace(line, "\"(\\\\.|[^\"\\\\])*\"", "\"\"");
            int c = s.IndexOf("//", StringComparison.Ordinal);
            return c >= 0 ? s.Substring(0, c) : s;
        }
    }
}
