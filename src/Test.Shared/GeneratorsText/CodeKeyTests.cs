namespace Test.Shared.GeneratorsText
{
    using System;
    using System.Collections.Generic;
    using System.ComponentModel;
    using System.Diagnostics;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Cases;

    /// <summary>
    /// The keys of the code templates against a real Python and a real Node.js: every program of the prompts is run as it is printed, and what it
    /// prints has to be the key. The generators work their keys out in C#, so this is a second way to each of them.
    /// </summary>
    public static class CodeKeyTests
    {
        private const string _Suite = "Generators-CodeKeys";
        private const int _Variants = 500;
        private const string _Python = "python";
        private const string _Marker = "waffle-next";
        private static readonly int[] _Seeds = new int[] { 11, 2026 };
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(2);

        private static readonly Lazy<string?> _Missing = new Lazy<string?>(() =>
        {
            foreach (string language in new string[] { _Python, "node" })
            {
                try
                {
                    using (Process? p = Process.Start(new ProcessStartInfo(Executable(language), "--version") { RedirectStandardOutput = true, RedirectStandardError = true }))
                    {
                        if (p == null || !p.WaitForExit(10000) || p.ExitCode != 0) return "needs Python 3 and Node.js";
                    }
                }
                catch (Win32Exception)
                {
                    return "needs Python 3 and Node.js";
                }
            }
            return null;
        });

        // Why programs cannot be run here, or null when they can.
        internal static string? Missing
        {
            get { return _Missing.Value; }
        }

        /// <summary>
        /// Create the suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Keys of the code templates against real interpreters", new List<TestCaseDescriptor>
            {
                Case("Trace", "code.trace: the program prints the key", c => new List<Program> { new Program(Fence(c), Reference(c, "ANSWER")) }),
                Case("Bug", "code.bug: the function returns what the prompt says, and the value of the test once the named line is corrected", Bug),
                Case("Control", "code.bug.none: the function returns the key and not the value of the test", Control),
                Case("Edit", "code.edit: the function returns both keys, before and after the edit", Edit),
                Case("Complexity", "code.complexity: the marked line runs as often as the key says", Count),
                Case("Growth", "code.complexity: the count grows as the class of the key", Growth),
                new TestCaseDescriptor(_Suite, "Regex", "code.regex: the reference pattern takes every string that must match and no other", async ct =>
                {
                    foreach (int seed in _Seeds)
                    {
                        foreach (CaseInstance c in await TextCases.GenerateAsync("code.regex", _Variants, seed, 1000000, ct).ConfigureAwait(false))
                        {
                            Regex pattern = new Regex("^(?:" + Find(c.Sessions[0].Turns[0].Reference.Text, "ANSWER: `(.*)`") + ")$", RegexOptions.CultureInvariant, _Timeout);
                            List<string> yes = Listed(c, "must match:");
                            List<string> no = Listed(c, "must not match:");
                            CoreAssert.True(yes.Count > 1 && no.Count > 1 && !yes.Intersect(no).Any(), c.CaseId + " lists strings of both kinds");
                            foreach (string s in yes) CoreAssert.True(pattern.IsMatch(s), c.CaseId + ": " + s + " must match " + pattern);
                            foreach (string s in no) CoreAssert.True(!pattern.IsMatch(s), c.CaseId + ": " + s + " must not match " + pattern);
                        }
                    }
                })
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CaseInstance, List<Program>> programs)
        {
            string template = id switch { "Trace" => "code.trace", "Bug" => "code.bug", "Control" => "code.bug.none", "Edit" => "code.edit", _ => "code.complexity" };
            return new TestCaseDescriptor(_Suite, id, name, async ct =>
            {
                List<Program> all = new List<Program>();
                foreach (int seed in _Seeds)
                {
                    foreach (CaseInstance c in (await TextCases.GenerateAsync(template, _Variants, seed, 1000000, ct).ConfigureAwait(false)).Where(c => c.TemplateId == template))
                    {
                        foreach (Program p in programs(c))
                        {
                            p.CaseId = c.CaseId;
                            p.Language = c.Parameters["language"] == _Python ? _Python : "node";
                            all.Add(p);
                        }
                    }
                }
                foreach (string language in new string[] { _Python, "node" })
                {
                    List<Program> some = all.Where(p => p.Language == language).ToList();
                    CoreAssert.True(some.Count > 20, "programs for " + language + ": " + some.Count);
                    List<string> printed = await RunAsync(language, some.Select(p => p.Source).ToList(), ct).ConfigureAwait(false);
                    CoreAssert.Equal(some.Count, printed.Count, "outputs of " + language);
                    for (int i = 0; i < some.Count; i++) CoreAssert.True(some[i].Accepts(printed[i]), some[i].CaseId + " prints " + printed[i] + ", expected " + some[i].Expected + ":\n" + some[i].Source);
                }
            }, skipReason: _Missing.Value);
        }

        private static List<Program> Bug(CaseInstance c)
        {
            string prompt = Prompt(c);
            string code = Unnumbered(Fence(c));
            string call = Find(prompt, "Test: `(.*?)` should return");
            string reference = c.Sessions[0].Turns[0].Reference.Text;
            int line = Int32.Parse(Find(reference, @"Line (\d+) is the bug"), CultureInfo.InvariantCulture);
            return new List<Program>
            {
                new Program(code + "\n" + Print(c, call), Find(prompt, @"but it returns (.*)\.\n")),
                new Program(Replace(code, line, Find(reference, "is the bug: `(.*?)` should be"), Find(reference, "should be `(.*?)`")) + "\n" + Print(c, call), Find(prompt, "should return (.*), but it returns"))
            };
        }

        private static List<Program> Control(CaseInstance c)
        {
            string prompt = Prompt(c);
            string key = Reference(c, "EXPECTED");
            CoreAssert.True(Find(prompt, "should return (.*), but it returns") != key, c.CaseId + ": the test is wrong");
            return new List<Program> { new Program(Unnumbered(Fence(c)) + "\n" + Print(c, Find(prompt, "Test: `(.*?)` should return")), key) };
        }

        private static List<Program> Edit(CaseInstance c)
        {
            string prompt = Prompt(c);
            string code = Unnumbered(Fence(c));
            string call = Find(prompt, "What does `(.*?)` return");
            int line = Int32.Parse(Find(prompt, @"changes line (\d+) from"), CultureInfo.InvariantCulture);
            return new List<Program>
            {
                new Program(code + "\n" + Print(c, call), Reference(c, "BEFORE")),
                new Program(Replace(code, line, Find(prompt, @"changes line \d+ from `(.*?)` to"), Find(prompt, @"changes line \d+ from `.*?` to `(.*?)` \(")) + "\n" + Print(c, call), Reference(c, "ANSWER"))
            };
        }

        private static List<Program> Count(CaseInstance c)
        {
            return new List<Program> { new Program(Counted(c, new List<string> { Find(Prompt(c), "during the call `(.*?)`") }), Reference(c, "COUNT")) };
        }

        private static List<Program> Growth(CaseInstance c)
        {
            string call = Find(Prompt(c), "during the call `(.*?)`");
            int[] sizes = c.Parameters["class"] == "2^n" ? new int[] { 6, 12 } : new int[] { 32, 128 };
            List<string> calls = sizes.Select(n => Regex.Replace(call, @"\(\d+", "(" + n.ToString(CultureInfo.InvariantCulture), RegexOptions.None, _Timeout)).ToList();
            return new List<Program> { new Program(Counted(c, calls), c.Parameters["class"]) { Growth = true } };
        }

        // The function with a counter in front of the marked line, one call after the other, and the count of each.
        private static string Counted(CaseInstance c, List<string> calls)
        {
            bool python = c.Parameters["language"] == _Python;
            StringBuilder sb = new StringBuilder(python ? "seen = [0]\n" : "const seen = [0];\n");
            foreach (string line in Fence(c).Split('\n'))
            {
                Match m = Regex.Match(line, @"^(\s*)(.*?)\s+(?:#|//) here$", RegexOptions.None, _Timeout);
                if (m.Success) sb.Append(m.Groups[1].Value).Append(python ? "seen[0] += 1\n" : "seen[0] += 1;\n").Append(m.Groups[1].Value).Append(m.Groups[2].Value).Append('\n');
                else sb.Append(line).Append('\n');
            }
            foreach (string call in calls) sb.Append("seen[0] = 0").Append(python ? "\n" : ";\n").Append(call).Append(python ? "\n" : ";\n").Append(python ? "print(seen[0])\n" : "console.log(seen[0]);\n");
            return sb.ToString();
        }

        private static string Print(CaseInstance c, string call)
        {
            return c.Parameters["language"] == _Python ? "print(" + call + ")" : "console.log(String(" + call + "));";
        }

        private static string Replace(string code, int line, string from, string to)
        {
            string[] lines = code.Split('\n');
            string old = lines[line - 1];
            CoreAssert.Equal(from, old.Trim(), "line " + line);
            lines[line - 1] = old.Substring(0, old.Length - old.TrimStart().Length) + to;
            return String.Join("\n", lines);
        }

        private static string Prompt(CaseInstance c)
        {
            return c.Sessions[0].Turns[0].User;
        }

        private static string Reference(CaseInstance c, string tag)
        {
            return Find(c.Sessions[0].Turns[0].Reference.Text, "(?m)^" + tag + ": (.*)$");
        }

        private static string Fence(CaseInstance c)
        {
            return Find(Prompt(c), @"(?s)```\w+\n(.*?)```").TrimEnd('\n');
        }

        private static string Unnumbered(string code)
        {
            return Regex.Replace(code, @"(?m)^\s*\d+ \| ", "", RegexOptions.None, _Timeout);
        }

        private static List<string> Listed(CaseInstance c, string heading)
        {
            string prompt = Prompt(c);
            string after = prompt.Substring(prompt.IndexOf(heading, StringComparison.Ordinal) + heading.Length + 1);
            return after.Split('\n').TakeWhile(l => l.StartsWith("- ", StringComparison.Ordinal)).Select(l => l.Substring(2)).ToList();
        }

        private static string Find(string text, string pattern)
        {
            Match m = Regex.Match(text, pattern, RegexOptions.None, _Timeout);
            CoreAssert.True(m.Success, pattern + " is in: " + text);
            return m.Groups[1].Value;
        }

        private static string Executable(string language)
        {
            return language == _Python ? (OperatingSystem.IsWindows() ? "python" : "python3") : "node";
        }

        // Every program in a scope of its own, in one process: a start for each would take minutes.
        internal static async Task<List<string>> RunAsync(string language, List<string> programs, CancellationToken token)
        {
            string folder = Path.Combine(Path.GetTempPath(), "waffle-keys-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string file = Path.Combine(folder, language == _Python ? "keys.py" : "keys.js");
                StringBuilder sb = new StringBuilder();
                foreach (string program in programs)
                {
                    string text = JsonSerializer.Serialize(program, KeyTestJson.Default.String);
                    if (language == _Python) sb.Append("exec(").Append(text).Append(", {})\nprint(\"").Append(_Marker).Append("\")\n");
                    else sb.Append("new Function(\"console\", ").Append(text).Append(")(console);\nconsole.log(\"").Append(_Marker).Append("\");\n");
                }
                await File.WriteAllTextAsync(file, sb.ToString(), new UTF8Encoding(false), token).ConfigureAwait(false);
                using (Process p = Process.Start(new ProcessStartInfo(Executable(language), "\"" + file + "\"") { RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = folder })!)
                {
                    Task<string> errors = p.StandardError.ReadToEndAsync(token);
                    string output = await p.StandardOutput.ReadToEndAsync(token).ConfigureAwait(false);
                    await p.WaitForExitAsync(token).ConfigureAwait(false);
                    CoreAssert.Equal(0, p.ExitCode, language + " ends well: " + await errors.ConfigureAwait(false));
                    List<string> parts = output.Replace("\r\n", "\n", StringComparison.Ordinal).Split(_Marker + "\n").Select(o => o.Trim('\n')).ToList();
                    parts.RemoveAt(parts.Count - 1);
                    return parts;
                }
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        private sealed class Program
        {
            public string Source { get; }

            public string Expected { get; }

            public string CaseId { get; set; } = "";

            public string Language { get; set; } = "";

            public bool Growth { get; set; } = false;

            public Program(string source, string expected)
            {
                Source = source;
                Expected = expected;
            }

            public bool Accepts(string printed)
            {
                if (!Growth) return printed == Expected;
                double[] counts = printed.Split('\n').Select(l => Double.Parse(l, CultureInfo.InvariantCulture)).ToArray();
                double ratio = counts[1] / counts[0];
                // From 32 to 128, and from 6 to 12 for the exponential one.
                switch (Expected)
                {
                    case "1": return ratio == 1;
                    case "log n": return ratio > 1 && ratio < 2.5;
                    case "n": return ratio > 3.5 && ratio < 4.5;
                    case "n log n": return ratio > 4.5 && ratio < 8;
                    case "n^2": return ratio > 12 && ratio < 20;
                    case "n^3": return ratio > 50 && ratio < 80;
                    default: return ratio > 15;
                }
            }
        }
    }
}
