namespace Test.Shared.GeneratorsText
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Generators.Code.Edits;
    using Waffle.Graders;
    using Waffle.Serialization;

    /// <summary>
    /// code.blocks and the editBlocks checker: blocks and unified diffs in the ways models write them, edits that do not
    /// apply, hostile replies, and cases whose expected files follow from the described changes.
    /// </summary>
    public static class CodeEditingTests
    {
        private const string _Suite = "Generators-CodeEditing";
        private const string _Before = "def a():\n    x = 1\n    return x\n\ndef b():\n    x = 1\n    return x\n";
        private const string _After = "def a():\n    x = 1\n    return x\n\ndef b():\n    x = 2\n    return x\n";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "code.blocks and the editBlocks checker", new List<TestCaseDescriptor>
            {
                Case("Blocks", "Blocks pass with fences, text around them, other line ends and white space at line ends", Blocks),
                Case("BlocksFail", "Text that is found twice or not at all, other files and other results fail", BlocksFail),
                Case("BlocksFormat", "Every broken block format is named", BlocksFormat),
                Case("Diff", "Diffs pass with and without line numbers, prefixes, times and fences", Diff),
                Case("DiffFail", "Diffs that do not apply or are not diffs fail", DiffFail),
                Case("DiffRoundTrip", "A written diff turns the old file into the new one for 300 random edits", DiffRoundTrip),
                Case("Hostile", "Huge and repeated input ends quickly with a clear result", Hostile),
                Case("BadChecks", "A check with missing or broken arguments is refused", BadChecks),
                Case("Guards", "Null, blank and out of range arguments are refused", Guards),
                new TestCaseDescriptor(_Suite, "Cases", "The expected files follow from the described changes, and every line to change is in its file more than once", CasesAsync)
            });
        }

        private static void Blocks()
        {
            const string block = "%% ONE f.py\ndef b():\n    x = 1\n%% TWO\ndef b():\n    x = 2\n%% SIX\n";
            Expect("PPP", block, "plain");
            Expect("PPP", "Here are the edits:\n\n```\n" + block + "```\nDone.", "one fence");
            Expect("PPP", "```python\n" + block.Replace("\n", "\r\n", StringComparison.Ordinal) + "```", "CRLF");
            Expect("PPP", block.Replace("x = 1\n", "x = 1  \n", StringComparison.Ordinal).Replace("TWO\n", "TWO \n", StringComparison.Ordinal).Replace("%% ONE f.py", "  %% ONE  `f.py`", StringComparison.Ordinal), "white space at line ends");
            Expect("PPP", "%% ONE f.py\ndef b():\n    x = 1\n    return x\n%% TWO\ndef b():\n    x = 3\n    return x\n%% SIX\n%% ONE f.py\n    x = 3\n%% TWO\n    x = 2\n%% SIX", "a second block that changes the result of the first");
            Expect("PPP", "%% ONE f.py\n" + _Before + "%% TWO\n" + _After + "%% SIX", "the whole file as one block");
        }

        private static void BlocksFail()
        {
            Expect("PFF", "%% ONE f.py\n    x = 1\n%% TWO\n    x = 2\n%% SIX", "found twice");
            Expect("PFF", "%% ONE f.py\ndef b():\n  x = 1\n%% TWO\ndef b():\n  x = 2\n%% SIX", "other indentation");
            Expect("PFF", "%% ONE f.py\nx = 1\n%% TWO\nx = 2\n%% SIX", "part of a line");
            Expect("PFF", "%% ONE g.py\ndef b():\n    x = 1\n%% TWO\ndef b():\n    x = 2\n%% SIX", "other file");
            Expect("PPF", "%% ONE f.py\ndef a():\n    x = 1\n%% TWO\ndef a():\n    x = 2\n%% SIX", "wrong function");
            Expect("PPF", "%% ONE f.py\ndef b():\n    x = 1\n%% TWO\ndef b():\nx = 2\n%% SIX", "indentation lost in the new text");
            Expect("PPF", "%% ONE f.py\ndef b():\n    x = 1\n%% TWO\n%% SIX", "deleted");
            // The first edit already gives the right file; the second one only fails to apply.
            Expect("PFP", "%% ONE f.py\ndef b():\n    x = 1\n%% TWO\ndef b():\n    x = 2\n%% SIX\n%% ONE f.py\ndef b():\n    x = 1\n%% TWO\ndef b():\n    x = 2\n%% SIX", "the same edit twice");
            Expect("PFF", "%% ONE f.py\ndef b():\n    x = 1\n%% TWO\ndef b():\n    x = 2\n%% SIX\n%% ONE f.py\nmissing\n%% TWO\n%% SIX".Replace("x = 2", "x = 5", StringComparison.Ordinal), "one of two edits applies");
        }

        private static void BlocksFormat()
        {
            foreach (string[] broken in new string[][]
            {
                new string[] { "", "no block" }, new string[] { "<<<<<<< SEARCH\nx\n=======\ny\n>>>>>>> REPLACE", "no block" }, new string[] { "%% ONE f.py\nx\n%% TWO\ny", "does not end" }, new string[] { "%% ONE f.py\nx\n%% SIX", "out of place" },
                new string[] { "%% TWO\nx\n%% SIX", "out of place" }, new string[] { "%% ONE f.py\nx\n%% ONE f.py", "before the one above ends" }, new string[] { "%% ONE\nx\n%% TWO\ny\n%% SIX", "no file path" }, new string[] { "%% ONE f.py\n%% TWO\ny\n%% SIX", "no lines to find" },
                new string[] { "%% ONE f.py\nx\n%% TWO\ny\n%% TWO\nz\n%% SIX", "out of place" }
            })
            {
                List<CheckResult> r = Expect("FFF", broken[0], broken[0]);
                CoreAssert.True(r[0].Evidence!.Contains(broken[1], StringComparison.Ordinal), broken[0] + ": " + r[0].Evidence);
            }
        }

        private static void Diff()
        {
            const string head = "--- a/f.py\n+++ b/f.py\n";
            const string hunk = " def b():\n-    x = 1\n+    x = 2\n     return x\n";
            Expect("PPPp", head + "@@ -5,3 +5,3 @@\n" + hunk, "plain", true);
            Expect("PPPp", "Sure.\n```diff\ndiff --git a/f.py b/f.py\nindex 1..2 100644\n" + head + "@@ -5,3 +5,3 @@ def b():\n" + hunk + "```\nThis sets x.", "git");
            Expect("PPPp", "--- f.py\t2026-01-01\n+++ f.py\t2026-01-02\n@@ -5 +5 @@\n" + hunk + "\\ No newline at end of file\n", "no prefix and times", true);
            Expect("PPPf", head + "@@ -1,3 +1,3 @@\n" + hunk, "wrong line numbers", true);
            Expect("PPPf", head + "@@\n" + hunk, "no line numbers", true);
            Expect("PPPf", head + "@@ ... @@\n" + hunk, "dots", true);
            Expect("PPPp", head + "@@ -6,1 +6,1 @@\n-    x = 1\n+    x = 2\n", "twice in the file, but the line number says which", true);
            Expect("PPPp", head + "@@ -3,4 +3,4 @@\n     return x\n\n def b():\n-    x = 1\n+    x = 2\n\n", "blank context lines without a space", true);
            Expect("PPPp", head.Replace("\n", "\r\n", StringComparison.Ordinal) + "@@ -5,3 +5,3 @@\r\n" + hunk.Replace("\n", "\r\n", StringComparison.Ordinal), "CRLF", true);
            // The numbers of the second hunk count in the old file.
            string two = head + "@@ -1,2 +1,3 @@\n def a():\n+    # one\n     x = 1\n@@ -6,1 +7,1 @@\n-    x = 1\n+    x = 2\n";
            Expect("PPPp", two, "two hunks", true, _After.Replace("def a():\n", "def a():\n    # one\n", StringComparison.Ordinal));
            Dictionary<string, string> dashes = Args(true, "-- note\nx\n", "x\n");
            CoreAssert.Equal("PPPp", Marks(Run(dashes, head + "@@ -1,2 +1,1 @@\n--- note\n x\n")), "a removed line that starts with dashes");
        }

        private static void DiffFail()
        {
            const string head = "--- a/f.py\n+++ b/f.py\n";
            Expect("PFFf", head + "@@ -1 +1 @@\n-    x = 1\n+    x = 2\n", "found twice", true);
            Expect("PFFf", head + "@@ -5,2 +5,2 @@\n def c():\n-    x = 1\n+    x = 2\n", "other context", true);
            Expect("PFFf", "--- a/g.py\n+++ b/g.py\n@@ -5,2 +5,2 @@\n def b():\n-    x = 1\n+    x = 2\n", "other file", true);
            Expect("PPFp", head + "@@ -1,2 +1,2 @@\n def a():\n-    x = 1\n+    x = 2\n", "wrong function", true);
            foreach (string broken in new string[] { "", _After, "@@ -5,2 +5,2 @@\n def b():\n-    x = 1\n+    x = 2\n", head, head + "@@ five @@\n def b():\n", head + "@@ -5,0 +5,1 @@\n+    x = 2\n", "```\n" + head + "@@ -5,2 +5,2 @@\ndef b():\n-    x = 1\n+    x = 2\n```" })
                Expect("FFF", broken, broken, true);
        }

        private static void DiffRoundTrip()
        {
            for (int i = 0; i < 300; i++)
            {
                Waffle.Hashing.SeededRandom random = Waffle.Hashing.SeededRandom.From(i, "diff");
                List<string> before = Enumerable.Range(0, random.Range(1, 40)).Select(_ => "line " + random.Next(6)).ToList();
                List<string> after = before.SelectMany(l => random.Next(6) == 0 ? new string[0] : random.Next(6) == 0 ? new string[] { l, "new " + random.Next(3) } : new string[] { l }).ToList();
                string diff = UnifiedDiff.Write("f.py", before, after, random.Range(1, 3));
                CoreAssert.Equal(before.SequenceEqual(after), diff.Length < 1, "an empty diff means no change");
                // A hunk that only adds lines to an empty rest has nothing to find.
                if (diff.Length < 1 || UnifiedDiff.Read(diff.Split('\n')).Problem != null) continue;
                Dictionary<string, string> args = Args(true, String.Join("\n", before), after.Count < 1 ? "\n" : String.Join("\n", after));
                CoreAssert.Equal("PPPp", Marks(Run(args, diff)), "seed " + i + "\n" + diff);
            }
        }

        private static void Hostile()
        {
            Stopwatch time = Stopwatch.StartNew();
            string block = "%% ONE f.py\ndef b():\n    x = 1\n%% TWO\ndef b():\n    x = 1\n%% SIX\n";
            CoreAssert.True(Expect("FFF", String.Concat(Enumerable.Repeat(block, 101)), "101 blocks")[0].Evidence!.Contains("more than 100", StringComparison.Ordinal), "too many blocks");
            Expect("PPF", String.Concat(Enumerable.Repeat(block, 100)), "100 blocks that change nothing");
            CoreAssert.True(Expect("FFF", new string('x', EditBlocksChecker.MaxResponse + 1), "a long reply")[0].Evidence!.Contains("longer than", StringComparison.Ordinal), "too long");
            Expect("FFF", String.Concat(Enumerable.Repeat("%% ONE f.py\n", 15000)), "only starts");
            Expect("PFF", "%% ONE f.py\n" + String.Concat(Enumerable.Repeat("def a():\n", 20000)) + "%% TWO\n%% SIX", "a long text to find");
            Expect("PPF", "%% ONE f.py\ndef b():\n%% TWO\n" + String.Concat(Enumerable.Repeat("y\n", 90000)) + "%% SIX", "a long new text");
            Expect("FFF", "--- a/f.py\n+++ b/f.py\n" + String.Concat(Enumerable.Repeat("@@ -1 +1 @@\n x\n", 5000)), "many hunks", true);
            Expect("FFF", "--- a/f.py\n+++ b/f.py\n@@ -99999999999999999999 +1 @@\n x\n", "a huge line number", true);
            Expect("FFF", "--- a/f.py\n+++ b/f.py\n@@" + new string(' ', 100000) + "x\n", "a long hunk header", true);
            Expect("PFFf", "--- a/f.py\n+++ b/f.py\n@@ -999999999,1 +1 @@\n     x = 1\n", "a line far after the end", true);
            Expect("PFF", "%% ONE ../../etc/hosts\nx\n%% TWO\ny\n%% SIX", "a path outside is only a name that is not there");
            CoreAssert.True(time.Elapsed < TimeSpan.FromSeconds(10), "took " + time.Elapsed);
        }

        private static void BadChecks()
        {
            foreach (string name in new string[] { "files", "expected", "format", "open", "middle", "close" })
            {
                foreach (string? value in new string?[] { null, "", name == "format" ? "patch" : name == "files" || name == "expected" ? "[1" : name == "open" ? "%% TWO" : " " })
                {
                    Dictionary<string, string> args = Args(false, _Before, _After);
                    if (value == null) args.Remove(name);
                    else args[name] = value;
                    CoreAssert.Throws<GraderException>(() => Run(args, "x"), name + " = " + value);
                }
            }
            foreach (string files in new string[] { "{}", "null", "{\"f.py\":null}", "{\"f.py\":3}" })
            {
                Dictionary<string, string> args = Args(false, _Before, _After);
                args["files"] = files;
                CoreAssert.Throws<GraderException>(() => Run(args, "x"), files);
            }
        }

        private static void Guards()
        {
            CoreAssert.Throws<ArgumentNullException>(() => new EditBlocksChecker().Check(null!), "context");
            CoreAssert.Throws<ArgumentNullException>(() => new EditBlockFormat(null!, "b", "c"), "no marker");
            CoreAssert.Throws<ArgumentException>(() => new EditBlockFormat("a", " ", "c"), "blank marker");
            CoreAssert.Throws<ArgumentException>(() => new EditBlockFormat("a", "b", "a "), "same markers");
            CoreAssert.Throws<ArgumentNullException>(() => new EditBlockFormat("a", "b", "c").Read(null!), "lines");
            CoreAssert.Throws<ArgumentNullException>(() => UnifiedDiff.Read(null!), "diff lines");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => UnifiedDiff.Write("f", new string[] { "a" }, new string[] { "b" }, -1), "context below 0");
            CoreAssert.Throws<ArgumentException>(() => UnifiedDiff.Write("f", new string[UnifiedDiff.MaxLines + 1].Select(_ => "a").ToList(), new string[] { "b" }, 3), "too many lines");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new FileEdit { Line = -1 }, "line");
            CoreAssert.Equal("", new FileEdit { Path = null! }.Path, "path");
        }

        private static async Task CasesAsync(CancellationToken token)
        {
            int diffs = 0;
            foreach (CaseInstance c in await CodeTaskTests.CasesAsync("code.blocks", 200, 41, token).ConfigureAwait(false))
            {
                string prompt = c.Sessions[0].Turns[0].User;
                Dictionary<string, string> args = c.Graders[0].Checks[0].Args!;
                Dictionary<string, string> files = JsonSerializer.Deserialize(args["files"], WaffleJsonContext.Default.DictionaryStringString)!;
                Dictionary<string, string> expected = JsonSerializer.Deserialize(args["expected"], WaffleJsonContext.Default.DictionaryStringString)!;
                int level = Int32.Parse(c.Parameters["level"], System.Globalization.CultureInfo.InvariantCulture);
                CoreAssert.Equal(level < 4 ? 2 : 3, files.Count, c.CaseId + " files");
                foreach (KeyValuePair<string, string> f in files) CoreAssert.True(prompt.Contains("\n" + f.Key + "\n```" + c.Parameters["language"] + "\n" + f.Value + "```", StringComparison.Ordinal), c.CaseId + " shows " + f.Key);
                CoreAssert.True(files.All(f => f.Value != expected[f.Key]), c.CaseId + " changes every file");
                MatchCollection wishes = Regex.Matches(prompt, @"^\d\. In `(\w+)` in `([^`]+)`, (.*)\.$", RegexOptions.Multiline);
                CoreAssert.Equal(new int[] { 2, 3, 3, 4, 5 }[level - 1], wishes.Count, c.CaseId + " changes in one place");
                Match wide = Regex.Match(prompt, @"^1\. In every function in `([^`]+)` except (.*), replace the number (\d+) in the line `([^`]+)` with (\d+)\.$", RegexOptions.Multiline);
                CoreAssert.Equal(level > 2, wide.Success, c.CaseId + " has a change for a whole file");
                if (wide.Success)
                {
                    List<string> except = Regex.Matches(wide.Groups[2].Value, "`(\\w+)`").Select(m => m.Groups[1].Value).ToList();
                    string[] lines = files[wide.Groups[1].Value].Split('\n');
                    string inside = "";
                    for (int i = 0; i < lines.Length; i++)
                    {
                        Match head = Regex.Match(lines[i], @"^(?:def|function) (\w+)\(");
                        if (head.Success) inside = head.Groups[1].Value;
                        if (lines[i].Trim() == wide.Groups[4].Value && !except.Contains(inside)) lines[i] = lines[i].Replace(wide.Groups[3].Value, wide.Groups[5].Value, StringComparison.Ordinal);
                    }
                    files[wide.Groups[1].Value] = String.Join("\n", lines);
                }
                foreach (Match w in wishes)
                {
                    string file = files[w.Groups[2].Value];
                    int start = Regex.Match(file, "^(def|function) " + w.Groups[1].Value + @"\(", RegexOptions.Multiline).Index;
                    List<string> quoted = Regex.Matches(w.Groups[3].Value, "`([^`]+)`").Select(m => m.Groups[1].Value).ToList();
                    string line = Regex.Match(file.Substring(start), "^ *" + Regex.Escape(quoted[^1]) + "\n", RegexOptions.Multiline).Value;
                    CoreAssert.True(file.Split(line).Length > 2, c.CaseId + ": '" + line + "' is in the file once only");
                    Match number = Regex.Match(w.Groups[3].Value, @"^replace the number (\d+) .* with (\d+)$");
                    string changed = number.Success ? line.Replace(number.Groups[1].Value, number.Groups[2].Value, StringComparison.Ordinal) : quoted.Count > 1 ? line.Substring(0, line.Length - line.TrimStart().Length) + quoted[0] + "\n" + line : "";
                    int at = file.IndexOf(line, start, StringComparison.Ordinal);
                    files[w.Groups[2].Value] = file.Substring(0, at) + changed + file.Substring(at + line.Length);
                }
                foreach (KeyValuePair<string, string> f in files) CoreAssert.Equal(expected[f.Key], f.Value, c.CaseId + " " + f.Key);
                if (args["format"] == "diff") diffs++;
                else CoreAssert.True(prompt.Contains(args["open"] + " <path>\n", StringComparison.Ordinal) && prompt.Contains("\n" + args["middle"] + "\n", StringComparison.Ordinal) && prompt.Contains("\n" + args["close"] + "\n", StringComparison.Ordinal), c.CaseId + " shows the markers");
                // The reference keeps the rule of the prompt that every hunk fits one place, so its line numbers do not matter.
                string reference = c.Sessions[0].Turns[0].Reference.Text!;
                if (args["format"] == "diff") CoreAssert.Equal("PPPf", Marks(Run(args, Regex.Replace(reference, @"^@@ .*$", "@@", RegexOptions.Multiline))), c.CaseId + " without line numbers");
            }
            CoreAssert.Equal(100, diffs, "half of the cases ask for a diff");
        }

        private static List<CheckResult> Expect(string marks, string reply, string what, bool diff = false, string? after = null)
        {
            List<CheckResult> r = Run(Args(diff || reply.Contains("+++ b/f.py", StringComparison.Ordinal), _Before, after ?? _After), reply);
            CoreAssert.Equal(marks, Marks(r), what + ": " + String.Join("; ", r.Select(x => x.Evidence)));
            return r;
        }

        // P and F for passed and failed; small letters for results that do not count.
        private static string Marks(List<CheckResult> results)
        {
            return String.Concat(results.Select(r => r.Status == CheckStatusEnum.Passed ? (r.Required ? "P" : "p") : r.Required ? "F" : "f"));
        }

        private static Dictionary<string, string> Args(bool diff, string before, string after)
        {
            Dictionary<string, string> args = new Dictionary<string, string>
            {
                ["format"] = diff ? "diff" : "blocks",
                ["files"] = JsonSerializer.Serialize(new Dictionary<string, string> { ["f.py"] = before }, WaffleJsonContext.Default.DictionaryStringString),
                ["expected"] = JsonSerializer.Serialize(new Dictionary<string, string> { ["f.py"] = after }, WaffleJsonContext.Default.DictionaryStringString)
            };
            if (diff) return args;
            args["open"] = "%% ONE";
            args["middle"] = "%% TWO";
            args["close"] = "%% SIX";
            return args;
        }

        private static List<CheckResult> Run(Dictionary<string, string> args, string reply)
        {
            return new EditBlocksChecker().Check(new CheckerContext { Check = new CheckSpec { Id = "e", Checker = EditBlocksChecker.CheckerName, Args = args }, Response = reply });
        }

        private static TestCaseDescriptor Case(string id, string name, Action body)
        {
            return new TestCaseDescriptor(_Suite, id, name, ct =>
            {
                body();
                return Task.CompletedTask;
            });
        }
    }
}
