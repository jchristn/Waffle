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
        private static readonly string[] _Numbers = new string[] { "int", "long", "double", "decimal", "float", "short", "byte", "uint", "ulong", "ushort", "TimeSpan" };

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
                new TestCaseDescriptor(_Suite, "GuardedProperties", "Every property in the libraries and the tool checks for null and range", ct =>
                {
                    // The samples show that the search finds each way to write such a property.
                    foreach (string s in new string[] { "int A { get; set; }", "int? A { get; init; }", "string A { get; internal set; }", "List<string> A { get; protected set; }", "string A\n        {\n            get { return _A; }\n            set { _A = value; }\n        }" })
                        if (UnguardedProperties(("        public " + s).Split('\n')).Count != 1) throw new InvalidOperationException("The search does not find: " + s);
                    foreach (string s in new string[] { "string? A { get; set; }", "bool A { get; set; }", "int A { get; }", "int A { get; private set; }", "string? A\n        {\n            set { _A = value; }\n        }", "int A\n        {\n            set { _A = Guard.AtLeastZero(value); }\n        }" })
                        if (UnguardedProperties(("        public " + s).Split('\n')).Count != 0) throw new InvalidOperationException("The search finds: " + s);
                    List<string> found = _Libraries.Append("Waffle.Cli").SelectMany(l => UnguardedProperties(Path.Combine(root!, "src", l)).Select(f => l + "/" + f)).OrderBy(f => f, StringComparer.Ordinal).ToList();
                    if (found.Count > 0) throw new InvalidOperationException("Use a backing field with a null, range or clamp check (Guard): " + String.Join(", ", found.Take(200)));
                    return Task.CompletedTask;
                }, null, skip),
                new TestCaseDescriptor(_Suite, "GuardedNumbers", "Every number, time and enum that a public method takes is checked, or may be anything", ct =>
                {
                    // Null is checked by calling the methods, see NullSweep. The limits of a number are only in the code.
                    const string free = "/// <param name=\"b\">Number. Any value is valid.</param>\n        public ";
                    foreach (string s in new string[] { "void M(int a)\n        {\n            _A = a;\n        }", "M(string b,\n            double? a) : base(b)\n        {\n        }", "void M(int a)\n        {\n            _A = Guard.Add(a, 1);\n        }", "void M(DateTime a)\n        {\n            _A = a;\n        }", "void M(KindEnum a)\n        {\n            if (a == KindEnum.B) return;\n        }", "void M(int a, int b)\n        {\n            if (b < 0) return;\n        }" })
                        if (UnguardedNumbers(("        public " + s).Split('\n')).Count != 1) throw new InvalidOperationException("The search does not find: " + s);
                    foreach (string s in new string[] { "void M(int a)\n        {\n            if (a < 0) return;\n        }", "void M(int a)\n        {\n            Require.Range(a, 1, 2);\n        }", "void M(int a)\n        {\n            M(a, 1);\n        }", "M(int a) : this(a, 1)\n        {\n        }", "void M(out int a)\n        {\n        }", "void M(KindEnum a)\n        {\n            Guard.Defined(a, nameof(a));\n        }", "void M(TimeSpan a)\n        {\n            throw new NotSupportedException();\n        }" })
                        if (UnguardedNumbers(("        public " + s).Split('\n')).Count != 0) throw new InvalidOperationException("The search finds: " + s);
                    // What the documentation says about one parameter does not free the others.
                    if (UnguardedNumbers(("        " + free + "void M(int a, int b)\n        {\n            _A = a + b;\n        }").Split('\n')).Single() != "M(a)") throw new InvalidOperationException("The search does not tell parameters apart.");
                    List<string> found = _Libraries.Append("Waffle.Cli").SelectMany(l => Files(Path.Combine(root!, "src", l)).SelectMany(f => UnguardedNumbers(File.ReadAllLines(f)).Select(n => l + "/" + Path.GetFileName(f) + ":" + n))).ToList();
                    if (found.Count > 0) throw new InvalidOperationException("Check the range, or say \"Any value is valid.\" in the documentation: " + String.Join(", ", found.Take(200)));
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
            return Files(dir).SelectMany(f => UnguardedProperties(File.ReadAllLines(f)).Select(p => Path.GetRelativePath(dir, f).Replace('\\', '/') + ":" + p)).ToHashSet(StringComparer.Ordinal);
        }

        private static List<string> UnguardedProperties(string[] lines)
        {
            // Numbers need a range and non-nullable references need a null check. Enums must refuse numbers that are no
            // member. Booleans, dates, structs and optional
            // references have no invalid value that a setter could catch. A number that may be anything, such as an exit
            // code, says "Any value is valid." in its documentation. Private setters belong to the code of the type itself.
            Regex property = new Regex(@"^\s+(?:public|internal|protected)(?: static| virtual| override| required)* ([\w<>?,\. \[\]]+?) (\w+)( \{ get; (?:internal |protected )?(?:set|init); \}.*)?$", RegexOptions.CultureInvariant);
            Regex plain = new Regex(@"^\s+(?:internal |protected )?(?:set|init) \{ _\w+ = value; \}", RegexOptions.CultureInvariant);
            List<string> ret = new List<string>();
            string docs = "";
            string open = "";
            foreach (string line in lines)
            {
                if (line.TrimStart().StartsWith("///", StringComparison.Ordinal))
                {
                    docs += line;
                    continue;
                }
                bool anyValue = docs.Contains("Any value is valid.", StringComparison.Ordinal);
                docs = "";
                if (open.Length > 0 && plain.IsMatch(line)) ret.Add(open);
                Match m = property.Match(line);
                if (!m.Success) continue;
                string type = m.Groups[1].Value;
                bool number = _Numbers.Contains(type.TrimEnd('?'));
                bool free = anyValue || (!number && (type.EndsWith('?') || type == "bool" || type == "DateTime" || type == "CellStyle"));
                // Without an accessor on the same line, the setter follows.
                open = free || m.Groups[3].Success ? "" : m.Groups[2].Value;
                if (!free && m.Groups[3].Success) ret.Add(m.Groups[2].Value);
            }
            return ret;
        }

        private static List<string> UnguardedNumbers(string[] lines)
        {
            Regex method = new Regex(@"^ {8}public (?:[\w<>?,\. \[\]]+ )?(\w+)(?:<[\w, ]+>)?\(", RegexOptions.CultureInvariant);
            List<string> ret = new List<string>();
            string docs = "";
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].TrimStart().StartsWith("///", StringComparison.Ordinal))
                {
                    docs += lines[i];
                    continue;
                }
                Match m = method.Match(lines[i]);
                // Said of one parameter, or of all of them in the summary.
                bool anyValue = Regex.Replace(docs, "<param name.*?</param>", "").Contains("Any value is valid.", StringComparison.Ordinal);
                HashSet<string> free = Regex.Matches(docs, "<param name=\"(\\w+)\">((?!</param>).)*Any value is valid\\.").Select(x => x.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
                docs = "";
                if (!m.Success || lines[i].EndsWith(';')) continue;
                string head = "";
                for (; i < lines.Length && lines[i] != "        {"; i++) head += (head.Length < 1 ? lines[i] : lines[i].Trim()) + " ";
                string body = "";
                while (i < lines.Length && lines[i] != "        }") body += lines[i++] + "\n";
                if (anyValue || Regex.IsMatch(body, @"^ {8}\{\n {12}throw new NotSupportedException\(.*\);\n$")) continue;
                int colon = head.IndexOf(") :", StringComparison.Ordinal);
                string passed = colon < 0 ? "" : head.Substring(colon);
                // An overload that only hands its parameters on leaves the check to the other one.
                if (body.Count(c => c == ';') == 1 && Regex.IsMatch(body, @"\b" + m.Groups[1].Value + @"(<[\w, ]+>)?\(")) passed += body;
                foreach (Match p in Regex.Matches(head.Substring(m.Length - 1, (colon < 0 ? head.Length : colon + 1) - m.Length + 1), @"(?<=[(,] ?)(this |out |ref |in )?(" + String.Join("|", _Numbers) + @"|DateTime|DateTimeOffset|\w+Enum)\??\s+(\w+)"))
                {
                    if (p.Groups[1].Value == "out " || free.Contains(p.Groups[3].Value)) continue;
                    // Asking for one member of an enum says nothing about the numbers that are no member.
                    bool member = p.Groups[2].Value.EndsWith("Enum", StringComparison.Ordinal);
                    string name = @"\b" + p.Groups[3].Value + @"\b";
                    bool found = Regex.IsMatch(passed, name) || Regex.IsMatch(body, @"(ThrowIf\w+|\bCheck|ValidateBufferArguments|Require\.\w+|(Cli|Runner)?Guard\.(?!Add\b)\w+|Math\.(Max|Min|Clamp))\((?:[^;()]|\([^()]*\))*" + name)
                        || (!member && (Regex.IsMatch(body, name + @" (\?\?|==|!=|<|>|<=|>=|is) ") || Regex.IsMatch(body, @" (<|>|<=|>=) " + name)));
                    if (!found) ret.Add(m.Groups[1].Value + "(" + p.Groups[3].Value + ")");
                }
            }
            return ret;
        }

        private static IEnumerable<string> Files(string dir)
        {
            return Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories).Where(f =>
            {
                string rel = Path.GetRelativePath(dir, f).Replace('\\', '/');
                return !rel.StartsWith("bin/", StringComparison.Ordinal) && !rel.StartsWith("obj/", StringComparison.Ordinal);
            });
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
                        && !rel.StartsWith(".git/", StringComparison.Ordinal) && !rel.StartsWith(".claude/", StringComparison.Ordinal) && !rel.Contains("node_modules/", StringComparison.Ordinal) && !rel.Contains("test-results/", StringComparison.Ordinal) && !rel.StartsWith("results/", StringComparison.Ordinal) && !rel.StartsWith(".run/", StringComparison.Ordinal);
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
