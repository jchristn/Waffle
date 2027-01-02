namespace Test.Shared.GeneratorsCoding
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using System.Text.Json.Nodes;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.GeneratorsHard;
    using Touchstone.Core;
    using Waffle.Cases;

    /// <summary>
    /// The code.types tests: the .NET SDK, Go and Node.js stop at the line of the key, or at none, and print its number last.
    /// </summary>
    public static class TypesTests
    {
        private const string _Suite = "Generators-Types";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "code.types", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Sound", "Distinct cases, levels, references that pass and hints that fail", async ct =>
                {
                    await CodingCases.Sound("code.types.nullability", 5, "CodeGuesser", ct).ConfigureAwait(false);
                    await CodingCases.Sound("code.types.sound", 5, null, ct).ConfigureAwait(false);
                }),
                new TestCaseDescriptor(_Suite, "CSharp", "The .NET SDK agrees with the keys", ct => Real("csharp", CSharp, ct), skipReason: Runtimes.Has("dotnet", "--version") ? null : "needs the .NET SDK"),
                new TestCaseDescriptor(_Suite, "Go", "Go agrees with the keys", ct => Real("go", Go, ct), skipReason: Runtimes.Has("go", "version") ? null : "needs Go"),
                new TestCaseDescriptor(_Suite, "TypeScript", "Node.js agrees with the keys", ct => Real("typescript", TypeScript, ct), skipReason: Runtimes.Has("node", "--experimental-strip-types --version") ? null : "needs Node.js 22.6 or later"),
                new TestCaseDescriptor(_Suite, "Replies", "The line and the number pass in any usual form", async ct =>
                {
                    CaseInstance c = (await HardCases.Make("code.types.nullability", 6, 4, ct).ConfigureAwait(false)).First(x => x.Parameters["language"] == "csharp");
                    string line = HardCases.One(HardCases.Reference(c), "(?m)^LINE: ([^\n]*)$");
                    string number = HardCases.Key(c);
                    await CodingCases.Judged(c, ct,
                        "+LINE: " + line + "\nANSWER: " + number,
                        "+**LINE: " + line + "**\n**ANSWER: " + number + "**",
                        "+The cast fails.\n\nLINE: line " + line + "\nANSWER: `" + number + "`",
                        "+**LINE:** " + line + "\n**ANSWER:** " + number + ".",
                        "+ANSWER: " + number + "\nLINE: " + line,
                        "+LINE: " + line + " (InvalidCastException or NullReferenceException)\nANSWER: " + number + " is the last number printed",
                        "+LINE: NONE would be wrong, as the value is null.\nLINE: " + line + "\nANSWER: " + number,
                        "-LINE: NONE\nANSWER: " + number,
                        "-LINE: " + line + "\nANSWER: " + number + "1",
                        "-LINE: " + line + "0\nANSWER: " + number,
                        "-LINE: 1\nANSWER: " + number,
                        "-LINE: " + line,
                        "-ANSWER: " + number,
                        "-LINE: 1 or " + line + "\nANSWER: " + number,
                        "-It throws before it prints anything.").ConfigureAwait(false);
                }),
                new TestCaseDescriptor(_Suite, "Strategies", "An answer that looks at nothing gets at most half", async ct =>
                {
                    double none = 0;
                    foreach (string t in new string[] { "code.types.nullability", "code.types.sound" }) none += await CodingCases.Mean(await HardCases.Make(t, 50, 5, ct).ConfigureAwait(false), c => "LINE: NONE\nANSWER: 5", ct).ConfigureAwait(false) / 2;
                    CoreAssert.True(none <= 0.5, "NONE everywhere " + none);
                })
            });
        }

        private static async Task Real(string language, Func<List<string>, CancellationToken, Task<string>> run, CancellationToken token)
        {
            List<CaseInstance> cases = (await CodingCases.Many("code.types.nullability", 12, 30, token).ConfigureAwait(false)).Concat(await CodingCases.Many("code.types.sound", 12, 30, token).ConfigureAwait(false)).Where(c => c.Parameters["language"] == language).ToList();
            CoreAssert.True(cases.Count > 200, language + ": " + cases.Count);
            List<string> programs = cases.Select(c => Regex.Replace(Regex.Match(HardCases.Prompt(c), @"```\w+\n(.*?)\n```", RegexOptions.Singleline).Groups[1].Value, @"^ ?\d+ \| ?", "", RegexOptions.Multiline)).ToList();
            string[] printed = (await run(programs, token).ConfigureAwait(false)).TrimEnd('\n').Split('\n');
            CoreAssert.Equal(cases.Count, printed.Length, "outputs of " + language);
            for (int i = 0; i < cases.Count; i++)
            {
                string key = HardCases.One(HardCases.Reference(cases[i]), "(?m)^LINE: ([^\n]*)$") + " " + HardCases.Key(cases[i]);
                CoreAssert.True(key == printed[i], cases[i].CaseId + " should give " + key + " and gives " + printed[i] + "\n" + HardCases.Prompt(cases[i]));
            }
        }

        // Each program is a class with its types inside. The line comes from #line and the stack trace.
        private static Task<string> CSharp(List<string> programs, CancellationToken token)
        {
            StringBuilder sb = new StringBuilder("using System;\nusing System.Collections.Generic;\nusing System.Diagnostics;\nusing System.Linq;\nusing System.Text;\n");
            for (int i = 0; i < programs.Count; i++)
            {
                string[] lines = programs[i].Split('\n');
                int types = Array.FindIndex(lines, l => l.StartsWith("struct ", StringComparison.Ordinal));
                sb.Append("class P").Append(i).Append("\n{\n").Append(String.Join("\n", lines.Skip(types))).Append("\npublic static void Run(StringBuilder Out)\n{\n#line 1 \"p").Append(i).Append(".cs\"\n");
                sb.Append(String.Join("\n", lines.Take(types)).Replace("Console.WriteLine(total)", "Out.Append(total).Append('\\n')", StringComparison.Ordinal)).Append("\n#line default\n}\n}\n");
            }
            sb.Append("static class Program\n{\nstatic void Main()\n{\n");
            for (int i = 0; i < programs.Count; i++) sb.Append("Try(P").Append(i).Append(".Run);\n");
            sb.Append("}\nstatic void Try(Action<StringBuilder> run)\n{\nStringBuilder o = new StringBuilder();\nstring line = \"NONE\";\ntry { run(o); }\ncatch (Exception e) { line = new StackTrace(e, true).GetFrames().First(f => (f.GetMethod().DeclaringType?.Name ?? \"\").StartsWith(\"P\") && f.GetMethod().Name == \"Run\").GetFileLineNumber().ToString(); }\nConsole.WriteLine(line + \" \" + o.ToString().TrimEnd('\\n').Split('\\n').Last());\n}\n}\n");
            string version = Environment.Version.Major.ToString(CultureInfo.InvariantCulture);
            string project = "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net" + version + ".0</TargetFramework><Nullable>disable</Nullable><DebugType>portable</DebugType><Optimize>false</Optimize><UseAppHost>false</UseAppHost><WarningLevel>0</WarningLevel><TreatWarningsAsErrors>false</TreatWarningsAsErrors></PropertyGroup></Project>";
            return Runtimes.RunAsync("dotnet", new List<string> { "run", "--project", "p.csproj", "-v", "q" }, new Dictionary<string, string> { { "Program.cs", sb.ToString() }, { "p.csproj", project } }, token);
        }

        // Each program is a function with its types inside, in one file whose first line is known.
        private static Task<string> Go(List<string> programs, CancellationToken token)
        {
            List<string> file = new List<string> { "package main", "import (", "\"fmt\"", "\"runtime\"", ")" };
            StringBuilder table = new StringBuilder();
            for (int i = 0; i < programs.Count; i++)
            {
                string[] lines = programs[i].Split('\n');
                int main = Array.IndexOf(lines, "func main() {");
                file.Add("func p" + i + "(out *[]int) {");
                file.AddRange(lines.Skip(4).Take(main - 4));
                file.Add("_ = Crate{}");
                // The body starts at the line after func main.
                table.Append("try(p").Append(i).Append(", ").Append(file.Count - main - 1).Append(")\n");
                file.AddRange(lines.Skip(main + 1).Select(l => l.Replace("fmt.Println(total)", "*out = append(*out, total)", StringComparison.Ordinal)));
            }
            file.Add("func try(p func(*[]int), offset int) {\nvar out []int\nline := \"NONE\"\nfunc() {\ndefer func() {\nif e := recover(); e != nil {\nfor i := 1; ; i++ {\npc, _, l, ok := runtime.Caller(i)\nif !ok { break }\nif n := runtime.FuncForPC(pc).Name(); len(n) > 6 && n[:6] == \"main.p\" { line = fmt.Sprint(l - offset); break }\n}\n}\n}()\np(&out)\n}()\nfmt.Println(line, out[len(out)-1])\n}");
            file.Add("func main() {\n" + table + "}");
            return Runtimes.RunAsync("go", new List<string> { "run", "main.go" }, new Dictionary<string, string> { { "main.go", String.Join("\n", file) + "\n" } }, token);
        }

        // Each program is a file of its own, which one script imports.
        private static Task<string> TypeScript(List<string> programs, CancellationToken token)
        {
            Dictionary<string, string> files = new Dictionary<string, string> { { "package.json", "{\"type\":\"module\"}" } };
            for (int i = 0; i < programs.Count; i++) files["p" + i + ".ts"] = programs[i].Replace("console.log(total)", "globalThis.out.push(total)", StringComparison.Ordinal);
            files["run.js"] = "for (let i = 0; i < " + programs.Count + "; i++) {\n  globalThis.out = [];\n  let line = 'NONE';\n  try { await import('./p' + i + '.ts'); }\n  catch (e) { line = /p\\d+\\.ts:(\\d+)/.exec(e.stack)?.[1] ?? e.stack; }\n  console.log(line, globalThis.out.at(-1));\n}\n";
            return Runtimes.RunAsync("node", new List<string> { "--experimental-strip-types", "--no-warnings", "run.js" }, files, token);
        }
    }
}
