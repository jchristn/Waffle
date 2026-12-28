namespace Test.Shared.Packs
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Exceptions;
    using Waffle.Graders;
    using Waffle.Packs;
    using Waffle.Workspaces;

    /// <summary>
    /// The pack format: every problem with its path, hostile manifests and files, the content hash, conversion and the
    /// shipped packs.
    /// </summary>
    public static class PackFormatTests
    {
        private const string _Suite = "PackFormat";
        private const string _Rubric = "{'type':'rubric','rubric':'r.md'}";
        private const string _Workbench = "workbench";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            string? links = OperatingSystem.IsWindows() ? "links need extra rights on Windows" : null;
            string? repo = RepoPaths.FindRoot() == null ? "needs the repository" : null;
            return new TestSuiteDescriptor(_Suite, "Task pack format", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Minimal", "A small pack loads with defaults", MinimalAsync),
                new TestCaseDescriptor(_Suite, "ProblemPaths", "Each kind of mistake is reported at its place", ProblemsAsync),
                new TestCaseDescriptor(_Suite, "AllAtOnce", "All problems of a manifest are reported together", AllAtOnceAsync),
                new TestCaseDescriptor(_Suite, "NotJson", "Broken, deep, huge and non-Unicode manifests are problems, not crashes", NotJsonAsync),
                new TestCaseDescriptor(_Suite, "Codes", "Every problem has a code of the list, with the values that belong to it", CodesAsync),
                new TestCaseDescriptor(_Suite, "Hash", "The hash covers paths and bytes and nothing else", HashAsync),
                new TestCaseDescriptor(_Suite, "Folder", "Loading a folder and loading its files give the same pack", FolderAsync),
                new TestCaseDescriptor(_Suite, "Links", "Links in a pack are refused", LinksAsync, null, links),
                new TestCaseDescriptor(_Suite, "FileNames", "File names that leave the pack or clash by case are refused", NamesAsync),
                new TestCaseDescriptor(_Suite, "Convert", "Conversion maps fields, lists the rest and keeps files byte exact", ConvertAsync),
                new TestCaseDescriptor(_Suite, "ConvertRefuses", "Conversion refuses a used target, a target in the source and unclear sources", ConvertRefusesAsync),
                new TestCaseDescriptor(_Suite, "Shipped", "The eight language packs and the workbench pack are valid, complete and fit the schema", ShippedAsync, null, repo),
                new TestCaseDescriptor(_Suite, "ShippedEncoding", "Shipped files that need a byte order mark and CRLF still have them", ShippedEncodingAsync, null, repo),
                new TestCaseDescriptor(_Suite, "SchemaRejects", "The schema rejects what the loader rejects", SchemaRejectsAsync, null, repo),
                new TestCaseDescriptor(_Suite, "Setters", "Models refuse null and out of range values", SettersAsync)
            });
        }

        private static void Expect(PackBuilder b, string path, string part)
        {
            TaskPack pack = b.Load();
            if (!pack.Problems.Any(p => p.Path == path && p.Message.Contains(part, StringComparison.Ordinal)))
                throw new InvalidOperationException("Expected a problem at " + path + " with \"" + part + "\" but got: " + String.Join(" | ", pack.Problems.Select(p => p.ToString())));
            CoreAssert.True(!pack.IsValid, "invalid");
            foreach (PackProblem problem in pack.Problems) CoreAssert.True(PackProblemCodes.All.Contains(problem.Code), "the code \"" + problem.Code + "\" of " + problem);
        }

        private static void ExpectCode(PackBuilder b, string path, string code, params string[] parameters)
        {
            PackProblem problem = b.Load().Problems.FirstOrDefault(p => p.Path == path) ?? throw new InvalidOperationException("Expected a problem at " + path + ".");
            CoreAssert.Equal(code, problem.Code, "code at " + path);
            for (int i = 0; i + 1 < parameters.Length; i += 2) CoreAssert.Equal(parameters[i + 1], problem.Parameters.GetValueOrDefault(parameters[i]), parameters[i] + " of " + code);
        }

        private static Task CodesAsync(CancellationToken token)
        {
            string command = "{'type':'command','commands':[{'executable':'x'}]}";
            CoreAssert.Equal(PackProblemCodes.All.Count, PackProblemCodes.All.Distinct(StringComparer.Ordinal).Count(), "each code once");
            CoreAssert.True(PackProblemCodes.All.All(c => Regex.IsMatch(c, "^pack[A-Z][A-Za-z]+$")), "form of the codes");
            ExpectCode(new PackBuilder { Id = "NO" }.Task("t", command), "$.id", PackProblemCodes.IdInvalid);
            ExpectCode(new PackBuilder { Extra = "'extra':1," }.Task("t", command), "$.extra", PackProblemCodes.FieldUnknown, "value", "extra");
            ExpectCode(new PackBuilder().Task("t", command, ",'toolchain':['b']"), "$.tasks[0].toolchain[0]", PackProblemCodes.ToolUnknown, "value", "b");
            ExpectCode(new PackBuilder().Task("t", command, ",'timeoutSeconds':0"), "$.tasks[0].timeoutSeconds", PackProblemCodes.NotWholeNumber, "min", "1", "max", "86400");
            ExpectCode(new PackBuilder().Task("t", command, ",'setup':'nope'"), "$.tasks[0].setup", PackProblemCodes.FolderMissing, "value", "nope");
            ExpectCode(new PackBuilder().Task("t", command, ",'setup':'../fixture'"), "$.tasks[0].setup", PackProblemCodes.PathUnsafe, "value", "../fixture");
            ExpectCode(new PackBuilder().Task("t", "{'type':'magic'}"), "$.tasks[0].grader.type", PackProblemCodes.CheckerUnknown);
            ExpectCode(new PackBuilder().Task("t", "{'type':'seededSet'}"), "$.tasks[0].grader", PackProblemCodes.PassesAlways);
            ExpectCode(new PackBuilder().Task("t", "{'type':'mutation','commands':[{'executable':'x'}],'mutants':[{'id':'m','file':'value.txt','find':'nope','replace':'y'}]}"), "$.tasks[0].grader.mutants[0].find", PackProblemCodes.TextMissing, "file", "value.txt");
            CoreAssert.Equal(PackProblemCodes.ManifestMissing, TaskPackLoader.FromFiles(new Dictionary<string, byte[]>()).Problems.Single().Code, "no manifest");
            return Task.CompletedTask;
        }

        private static Task MinimalAsync(CancellationToken token)
        {
            TaskPack pack = new PackBuilder().Add("r.md", "Be good.").Task("one", "{'type':'command','commands':[{'executable':'x'}]}").Task("two", _Rubric, ",'toolchain':[]").Valid();
            CoreAssert.Equal("small", pack.Id, "id");
            CoreAssert.Equal(3, pack.Manifest.Version, "version");
            CoreAssert.Equal(600, pack.Manifest.Tasks[0].Grader.Commands[0].TimeoutSeconds, "default timeout");
            CoreAssert.Equal(0, pack.Manifest.Tasks[0].Grader.Commands[0].ExpectedExitCode, "default exit code");
            CoreAssert.True(pack.Manifest.Tasks[0].RunsCommands && !pack.Manifest.Tasks[1].RunsCommands && pack.RunsCommands, "which tasks run commands");
            CoreAssert.True(pack.FindTask("two") != null && pack.FindTask("three") == null && pack.FindTask(null) == null, "find a task");
            CoreAssert.Equal("value.txt", String.Join(",", pack.FilesIn("fixture")), "files");
            return Task.CompletedTask;
        }

        private static Task ProblemsAsync(CancellationToken token)
        {
            string command = "{'type':'command','commands':[{'executable':'x'}]}";
            foreach (string exe in new string[] { "/bin/sh", "../x", "C:\\\\x.exe", "a/../../b" })
                Expect(new PackBuilder().Task("t", "{'type':'command','commands':[{'executable':'" + exe + "'}]}"), "$.tasks[0].grader.commands[0].executable", "must be a program name");
            Expect(new PackBuilder(), "$.tasks", "at least one");
            Expect(new PackBuilder { Id = "Bad Id" }.Task("t", command), "$.id", "lowercase");
            Expect(new PackBuilder { Id = "../x" }.Task("t", command), "$.id", "lowercase");
            Expect(new PackBuilder { Extra = "'extra':1," }.Task("t", command), "$.extra", "not a known field");
            Expect(new PackBuilder { Extra = "'name':'again'," }.Task("t", command), "$.name", "twice");
            Expect(new PackBuilder { Extra = "'environment':{'A=B':'x'}," }.Task("t", command), "$.environment.A=B", "not a valid variable");
            Expect(new PackBuilder { Extra = "'environment':{'A':1}," }.Task("t", command), "$.environment.A", "must be text");
            Expect(new PackBuilder { Extra = "'verdicts':['PASS','pass']," }.Task("t", command), "$.verdicts[1]", "twice");
            Expect(new PackBuilder { Extra = "'toolchain':[{'name':'a','executable':'/x'}]," }.Task("t", command), "$.toolchain[0].executable", "must be a program name");
            Expect(new PackBuilder().Task("t", command).Task("t", command), "$.tasks[1].id", "twice");
            Expect(new PackBuilder().Task("t", command, ",'toolchain':['b']"), "$.tasks[0].toolchain[0]", "not in the pack's toolchain");
            Expect(new PackBuilder().Task("t", command, ",'timeoutSeconds':0"), "$.tasks[0].timeoutSeconds", "1 to 86400");
            Expect(new PackBuilder().Task("t", command, ",'timeoutSeconds':1.5"), "$.tasks[0].timeoutSeconds", "whole number");
            Expect(new PackBuilder().Task("t", command, ",'setup':'nope'"), "$.tasks[0].setup", "not a folder");
            Expect(new PackBuilder().Task("t", command, ",'setup':'../fixture'"), "$.tasks[0].setup", "parent folder");
            Expect(new PackBuilder().Task("t", command, ",'attachments':['/etc/passwd']"), "$.tasks[0].attachments[0]", "relative");
            Expect(new PackBuilder().Task("t", command, ",'attachments':['fixture/nope']"), "$.tasks[0].attachments[0]", "not a file");
            Expect(new PackBuilder().Task("t", command, ",'reference':{}"), "$.tasks[0].reference", "overlay, an output");
            Expect(new PackBuilder().Task("t", "{'type':'magic'}"), "$.tasks[0].grader.type", "must be one of");
            Expect(new PackBuilder().Task("t", "[]"), "$.tasks[0].grader", "object");
            Expect(new PackBuilder().Task("t", "{'type':'command','commands':[]}"), "$.tasks[0].grader.commands", "at least one");
            Expect(new PackBuilder().Task("t", "{'type':'command','commands':[{'executable':'x','timeoutSeconds':7201}]}"), "$.tasks[0].grader.commands[0].timeoutSeconds", "7200");
            Expect(new PackBuilder().Task("t", "{'type':'command','commands':[{'executable':'x','arguments':['a\\u0000b']}]}"), "$.tasks[0].grader.commands[0].arguments[0]", "zero");
            Expect(new PackBuilder().Task("t", "{'type':'command','mutants':[],'commands':[{'executable':'x'}]}"), "$.tasks[0].grader.mutants", "not a known field");
            string mutant = "{'type':'mutation','commands':[{'executable':'x'}],'mutants':[{'id':'m',";
            Expect(new PackBuilder().Task("t", mutant + "'file':'value.txt','find':'nope','replace':'y'}]}"), "$.tasks[0].grader.mutants[0].find", "not in value.txt");
            Expect(new PackBuilder().Task("t", mutant + "'file':'other.txt','find':'x','replace':'y'}]}"), "$.tasks[0].grader.mutants[0].file", "not in the fixture");
            Expect(new PackBuilder().Task("t", mutant + "'file':'../value.txt','find':'x','replace':'y'}]}"), "$.tasks[0].grader.mutants[0].file", "parent folder");
            Expect(new PackBuilder().Task("t", mutant + "'file':'value.txt','find':'old','replace':'old'}]}"), "$.tasks[0].grader.mutants[0].replace", "differ");
            Expect(new PackBuilder().Task("t", mutant + "'file':'value.txt','find':'','replace':'x'}]}"), "$.tasks[0].grader.mutants[0].find", "empty");
            Expect(new PackBuilder().Task("t", "{'type':'byteComparison','files':[{'path':'/x','expected':'fixture/value.txt'}]}"), "$.tasks[0].grader.files[0].path", "relative");
            Expect(new PackBuilder().Task("t", "{'type':'byteComparison','files':[{'path':'x','expected':'nope'}]}"), "$.tasks[0].grader.files[0].expected", "not a file");
            Expect(new PackBuilder().Task("t", "{'type':'seededSet'}"), "$.tasks[0].grader", "every answer would pass");
            Expect(new PackBuilder().Task("t", "{'type':'seededSet','seeded':[{'id':'a','keywords':[]}]}"), "$.tasks[0].grader.seeded[0].keywords", "at least one");
            Expect(new PackBuilder().Task("t", "{'type':'seededSet','seeded':[{'id':'a','keywords':[' ']}]}"), "$.tasks[0].grader.seeded[0].keywords[0]", "empty");
            Expect(new PackBuilder().Task("t", "{'type':'seededSet','minMatched':2,'seeded':[{'id':'a','keywords':['x']}]}"), "$.tasks[0].grader.minMatched", "more than");
            Expect(new PackBuilder().Task("t", "{'type':'seededSet','expectedVerdicts':['PASS']}"), "$.tasks[0].grader.expectedVerdicts[0]", "not in the pack's verdicts");
            Expect(new PackBuilder().Task("t", "{'type':'rubric'}"), "$.tasks[0].grader.rubric", "required");
            PackBuilder binary = new PackBuilder().Task("t", _Rubric);
            binary.Files["r.md"] = new byte[] { 0xFF, 0xFE, 0x00 };
            Expect(binary, "$.tasks[0].grader.rubric", "UTF-8");
            return Task.CompletedTask;
        }

        private static Task AllAtOnceAsync(CancellationToken token)
        {
            TaskPack pack = new PackBuilder { Id = "NO", Extra = "'what':1,'toolchain':{}," }.Task("ok", "{'type':'command'}").Task("Bad", _Rubric, ",'setup':'../x'").Load();
            foreach (string path in new string[] { "$.id", "$.what", "$.toolchain", "$.tasks[0].grader.commands", "$.tasks[1].id", "$.tasks[1].grader.rubric", "$.tasks[1].setup" })
                CoreAssert.True(pack.Problems.Any(p => p.Path == path), path + " is reported in " + String.Join(" | ", pack.Problems.Select(p => p.ToString())));
            return Task.CompletedTask;
        }

        private static Task NotJsonAsync(CancellationToken token)
        {
            List<byte[]> manifests = new List<byte[]>
            {
                Array.Empty<byte>(),
                Encoding.UTF8.GetBytes("{"),
                Encoding.UTF8.GetBytes("null"),
                Encoding.UTF8.GetBytes("[]"),
                Encoding.UTF8.GetBytes("{\"schemaVersion\":\"2.0\"}"),
                Encoding.UTF8.GetBytes(new string('[', 5000)),
                Encoding.UTF8.GetBytes("{\"id\":\"\\ud800\"}"),
                new byte[] { 0xFF, 0xFE, 0x7B, 0x00 },
                new byte[PackLimits.ManifestBytes + 1],
                Encoding.UTF8.GetBytes("{\"tasks\":[" + String.Join(",", Enumerable.Repeat("1", 5000)) + "]}")
            };
            foreach (byte[] manifest in manifests)
            {
                TaskPack pack = TaskPackLoader.FromFiles(new Dictionary<string, byte[]> { [TaskPack.ManifestFileName] = manifest });
                CoreAssert.True(!pack.IsValid && pack.Problems.Count > 0 && pack.Problems.Count <= PackLimits.Problems + 1, "a manifest of " + manifest.Length + " bytes has " + pack.Problems.Count + " problems");
            }
            CoreAssert.True(!TaskPackLoader.FromFiles(new Dictionary<string, byte[]>()).IsValid, "no manifest");
            Dictionary<string, byte[]> marked = new Dictionary<string, byte[]>(new PackBuilder().Task("t", "{'type':'command','commands':[{'executable':'x'}]}").Files);
            marked[TaskPack.ManifestFileName] = Encoding.UTF8.GetBytes("\ufeff// a comment\n" + new PackBuilder().Task("t", "{'type':'command','commands':[{'executable':'x'}]}").Manifest());
            CoreAssert.True(TaskPackLoader.FromFiles(marked).IsValid, "a byte order mark and comments are fine");
            Dictionary<string, byte[]> cluttered = new Dictionary<string, byte[]>(marked) { [".DS_Store"] = new byte[] { 1 }, ["a/Thumbs.db"] = new byte[] { 2 } };
            CoreAssert.Equal(TaskPackLoader.FromFiles(marked).ContentHash, TaskPackLoader.FromFiles(cluttered).ContentHash, "files of a file manager do not change the hash");
            return Task.CompletedTask;
        }

        private static Task HashAsync(CancellationToken token)
        {
            Func<PackBuilder> make = () => new PackBuilder().Add("fixture/b.txt", "b").Task("t", "{'type':'command','commands':[{'executable':'x'}]}");
            string hash = make().Valid().ContentHash;
            CoreAssert.True(Regex.IsMatch(hash, "^sha256:[0-9a-f]{64}$"), "format " + hash);
            PackBuilder other = new PackBuilder();
            other.Files.Clear();
            other.Add("fixture/b.txt", "b").Add("fixture/value.txt", "old\n").Task("t", "{'type':'command','commands':[{'executable':'x'}]}");
            CoreAssert.Equal(hash, other.Valid().ContentHash, "the order of files does not matter");
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal) { hash };
            CoreAssert.True(seen.Add(make().Add("fixture/value.txt", "old\r\n").Valid().ContentHash), "line endings count");
            CoreAssert.True(seen.Add(make().Add("fixture/c.txt", "").Valid().ContentHash), "an empty file counts");
            // The same bytes split differently between name and content.
            CoreAssert.True(seen.Add(make().Add("fixture/ab", "c").Valid().ContentHash), "ab + c");
            CoreAssert.True(seen.Add(make().Add("fixture/a", "bc").Valid().ContentHash), "a + bc");
            return Task.CompletedTask;
        }

        private static async Task FolderAsync(CancellationToken token)
        {
            PackBuilder b = new PackBuilder().Add("fixture/.gitignore", "bin/\n").Task("t", "{'type':'command','commands':[{'executable':'x'}]}");
            IWorkspace w = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (w.ConfigureAwait(false))
            {
                foreach (string file in b.Files.Keys) await w.WriteAsync("p/" + file, b.Files[file], token).ConfigureAwait(false);
                await PackAssert.WriteAsync(w, "p/waffle-pack.json", b.Manifest()).ConfigureAwait(false);
                await PackAssert.WriteAsync(w, "p/.DS_Store", "noise").ConfigureAwait(false);
                await PackAssert.WriteAsync(w, "not-a-pack/readme.md", "x").ConfigureAwait(false);
                TaskPack loaded = await TaskPackLoader.LoadAsync(Path.Combine(w.LocalPath!, "p"), token).ConfigureAwait(false);
                CoreAssert.True(loaded.IsValid, String.Join("; ", loaded.Problems));
                CoreAssert.Equal(b.Valid().ContentHash, loaded.ContentHash, "same hash");
                CoreAssert.Equal(1, (await TaskPackLoader.LoadAllAsync(w.LocalPath!, token).ConfigureAwait(false)).Count, "packs in a folder");
                await PackAssert.WriteAsync(w, "p/.git/config", "x").ConfigureAwait(false);
                CoreAssert.True(!(await TaskPackLoader.LoadAsync(Path.Combine(w.LocalPath!, "p"), token).ConfigureAwait(false)).IsValid, "a .git folder is refused");
                await PackAssert.ThrowsAsync<WaffleConfigurationException>(() => TaskPackLoader.LoadAsync(Path.Combine(w.LocalPath!, "missing"), token), "no such folder").ConfigureAwait(false);
            }
        }

        private static async Task LinksAsync(CancellationToken token)
        {
            foreach (bool folder in new bool[] { false, true })
            {
                PackBuilder b = new PackBuilder().Task("t", "{'type':'command','commands':[{'executable':'x'}]}");
                IWorkspace w = await PackAssert.NewAsync(token).ConfigureAwait(false);
                await using (w.ConfigureAwait(false))
                {
                    foreach (string file in b.Files.Keys) await w.WriteAsync(file, b.Files[file], token).ConfigureAwait(false);
                    await PackAssert.WriteAsync(w, "waffle-pack.json", b.Manifest()).ConfigureAwait(false);
                    string link = Path.Combine(w.LocalPath!, "fixture", "link");
                    if (folder) Directory.CreateSymbolicLink(link, "/");
                    else File.CreateSymbolicLink(link, "/etc/hosts");
                    TaskPack pack = await TaskPackLoader.LoadAsync(w.LocalPath!, token).ConfigureAwait(false);
                    CoreAssert.True(pack.Problems.Any(p => p.Path.Contains("fixture/link", StringComparison.Ordinal) && p.Message.Contains("link", StringComparison.Ordinal)), "the link is reported: " + String.Join("; ", pack.Problems));
                }
            }
        }

        private static Task NamesAsync(CancellationToken token)
        {
            foreach (string name in new string[] { "../x", "/x", "fixture/../../x", "fixture\\x", "fixture/a\nb", "fixture/VALUE.txt", ".git/config", "fixture/.waffle/x" })
            {
                PackBuilder b = new PackBuilder().Add(name, "x").Task("t", "{'type':'command','commands':[{'executable':'x'}]}");
                CoreAssert.True(!b.Load().IsValid, name + " is refused");
            }
            return Task.CompletedTask;
        }

        private static async Task ConvertAsync(CancellationToken token)
        {
            string manifest = "{'SchemaVersion':1,'id':'old','name':'Old','version':2,'owner':'x','fixture':{'path':'fixture','defaultBranch':'main'},"
                + "'toolchain':[{'name':'t','executable':'t','arguments':['-v'],'url':'u'}],'stageChecks':{'buildCommand':'t build && t link -x=1','testCommand':'t test > log'},"
                + "'tasks':[{'id':'a','title':'A','persona':'Coder','prompt':'p','timeoutMinutes':5,'weight':2,'grader':{'type':'Command','commands':[{'executable':'t','arguments':['x'],'cwd':'/'}],'retries':1}},"
                + "{'id':'b','title':'B','prompt':'p','timeoutMinutes':0,'grader':{'type':'seededSet','blockingSections':['Bugs'],'expectedVerdicts':['FAIL'],'maxFalsePositives':1,'seeded':[{'id':'s','description':'d','keywords':['k']}]}},"
                + "{'id':'c','title':'C','prompt':'p','grader':{'type':'rubric','rubric':'r.md','schema':'named'}}]}";
            byte[] exact = new byte[] { 0xEF, 0xBB, 0xBF, (byte)'x', 13, 10, 0, 254 };
            IWorkspace w = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (w.ConfigureAwait(false))
            {
                await PackAssert.WriteAsync(w, "in/old-pack.json", PackBuilder.Json(manifest)).ConfigureAwait(false);
                await w.WriteAsync("in/fixture/x.bin", exact, token).ConfigureAwait(false);
                await PackAssert.WriteAsync(w, "in/r.md", "rubric").ConfigureAwait(false);
                WorkspaceSnapshot before = await w.SnapshotAsync(token).ConfigureAwait(false);
                PackConversionResult r = await TaskPackConverter.ConvertAsync(Path.Combine(w.LocalPath!, "in"), Path.Combine(w.LocalPath!, "out"), token).ConfigureAwait(false);
                CoreAssert.True(!File.ReadAllBytes(Path.Combine(w.LocalPath!, "out", TaskPack.ManifestFileName)).Contains((byte)'\r'), "The manifest has the same bytes on every system.");
                CoreAssert.Equal("$.owner,$.fixture.defaultBranch,$.toolchain[0].url,$.stageChecks.testCommand,$.tasks[0].weight,$.tasks[0].grader.commands[0].cwd,$.tasks[0].grader.retries,$.tasks[1].timeoutMinutes",
                    String.Join(",", r.Unmapped.Select(u => u.Path)), "every unmapped field");
                CoreAssert.Equal("$.tasks[0].reference,$.tasks[1].reference,$.tasks[2].reference", String.Join(",", r.Problems.Select(p => p.Path)), "still to do");
                TaskPack pack = await TaskPackLoader.LoadAsync(r.Directory, token).ConfigureAwait(false);
                CoreAssert.True(pack.IsValid, String.Join("; ", pack.Problems));
                CoreAssert.Equal("t build|t link -x=1", String.Join("|", pack.Manifest.Checks.Build.Select(c => c.ToString())), "a command line without shell features");
                CoreAssert.Equal(0, pack.Manifest.Checks.Test.Count, "a command line that needs a shell is not guessed at");
                CoreAssert.Equal("Coder", pack.Manifest.Tasks[0].Labels["role"], "role");
                CoreAssert.Equal(300, pack.Manifest.Tasks[0].TimeoutSeconds, "minutes to seconds");
                CoreAssert.Equal("Bugs", pack.Manifest.Tasks[1].Grader.FindingSections.Single(), "sections");
                CoreAssert.Equal("named", pack.Manifest.Tasks[2].Grader.OutputSchemaName, "schema name");
                CoreAssert.Equal("FAIL", pack.Manifest.Verdicts.Single(), "verdicts are declared");
                CoreAssert.Equal(Convert.ToHexString(exact), Convert.ToHexString(pack.ReadFile("fixture/x.bin")), "bytes");
                List<WorkspaceChange> changes = before.ChangesTo(await w.SnapshotAsync(token).ConfigureAwait(false));
                CoreAssert.True(changes.All(c => c.Path.StartsWith("out/", StringComparison.Ordinal)), "the source is not changed");
            }
        }

        private static async Task ConvertRefusesAsync(CancellationToken token)
        {
            IWorkspace w = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (w.ConfigureAwait(false))
            {
                string root = w.LocalPath!;
                string source = Path.Combine(root, "in");
                await PackAssert.WriteAsync(w, "in/a-pack.json", "{}").ConfigureAwait(false);
                await PackAssert.WriteAsync(w, "used/file", "keep").ConfigureAwait(false);
                await PackAssert.WriteAsync(w, "two/a-pack.json", "{}").ConfigureAwait(false);
                await PackAssert.WriteAsync(w, "two/b-pack.json", "{}").ConfigureAwait(false);
                await PackAssert.WriteAsync(w, "done/waffle-pack.json", "{}").ConfigureAwait(false);
                await PackAssert.WriteAsync(w, "broken/a-pack.json", "{\"tasks\":3}").ConfigureAwait(false);
                await PackAssert.WriteAsync(w, "text/a-pack.json", "hello").ConfigureAwait(false);
                await PackAssert.ThrowsAsync<WaffleConfigurationException>(() => TaskPackConverter.ConvertAsync(source, Path.Combine(root, "used"), token), "used target").ConfigureAwait(false);
                await PackAssert.ThrowsAsync<WaffleConfigurationException>(() => TaskPackConverter.ConvertAsync(source, source, token), "target is the source").ConfigureAwait(false);
                await PackAssert.ThrowsAsync<WaffleConfigurationException>(() => TaskPackConverter.ConvertAsync(source, Path.Combine(source, "x"), token), "target in the source").ConfigureAwait(false);
                foreach (string name in new string[] { "two", "done", "broken", "text", "missing" })
                {
                    await PackAssert.ThrowsAsync<WaffleConfigurationException>(() => TaskPackConverter.ConvertAsync(Path.Combine(root, name), Path.Combine(root, "out"), token), name).ConfigureAwait(false);
                    CoreAssert.True(!Directory.Exists(Path.Combine(root, "out")), name + " writes nothing");
                }
                CoreAssert.Equal("keep", await PackAssert.ReadAsync(w, "used/file").ConfigureAwait(false), "the used target is untouched");
                await PackAssert.ThrowsAsync<ArgumentException>(() => TaskPackConverter.ConvertAsync(" ", root, token), "blank source").ConfigureAwait(false);
            }
        }

        private static JsonDocument Schema()
        {
            return JsonDocument.Parse(File.ReadAllBytes(Path.Combine(RepoPaths.FindRoot()!, "schemas", "waffle-pack-1.0.schema.json")));
        }

        private static async Task ShippedAsync(CancellationToken token)
        {
            string root = Path.Combine(RepoPaths.FindRoot()!, "packs");
            List<TaskPack> packs = await TaskPackLoader.LoadAllAsync(root, token).ConfigureAwait(false);
            CoreAssert.Equal("csharp,go,java,javascript,php,python,ruby,rust,workbench", String.Join(",", packs.Select(p => p.Id)), "packs");
            using (JsonDocument schema = Schema())
            {
                // Without commands this still proves the byte, review and output schema tasks.
                PackValidationResult[] results = await Task.WhenAll(packs.Select(p => new TaskPackEvaluator().ValidatePackAsync(p, new LocalWorkspaceProvider(), token))).ConfigureAwait(false);
                foreach (TaskPack pack in packs)
                {
                    CoreAssert.True(pack.IsValid, pack.Id + ": " + String.Join("; ", pack.Problems));
                    bool workbench = pack.Id == _Workbench;
                    CoreAssert.Equal(workbench ? "issue-fix,second-attempt,log-report" : "add-member,two-place-edit,fix-bug,bom-crlf,write-tests,review-defects,review-clean,write-plan,lint-diff,summarize-record", String.Join(",", pack.Manifest.Tasks.Select(t => t.Id)), pack.Id + " tasks");
                    foreach (PackTask task in pack.Manifest.Tasks) CoreAssert.True(task.Reference != null, pack.Id + "/" + task.Id + " has a reference");
                    using (JsonDocument manifest = JsonDocument.Parse(pack.ReadFile(TaskPack.ManifestFileName)))
                    {
                        List<SchemaViolation> violations = JsonSchemaValidator.Validate(schema.RootElement, manifest.RootElement);
                        CoreAssert.True(violations.Count < 1, pack.Id + " schema: " + String.Join("; ", violations.Select(v => v.Path + " " + v.Message)));
                    }
                    PackValidationResult r = results.Single(v => v.Pack == pack.Id);
                    CoreAssert.True(r.Valid && !r.Complete, pack.Id + " without commands: " + String.Join("; ", r.Problems));
                    // The four tasks of a language pack that run commands, and every task of the workbench.
                    CoreAssert.Equal(workbench ? 3 : 4, r.Tasks.Count(t => t.Skipped), pack.Id + " skipped tasks");
                }
            }
        }

        private static async Task ShippedEncodingAsync(CancellationToken token)
        {
            foreach (TaskPack pack in await TaskPackLoader.LoadAllAsync(Path.Combine(RepoPaths.FindRoot()!, "packs"), token).ConfigureAwait(false))
            {
                // Only the language packs have the task that compares bytes.
                if (pack.Id == _Workbench) continue;
                PackExpectedFile file = pack.FindTask("bom-crlf")!.Grader.Files.Single();
                foreach (string path in new string[] { "fixture/" + file.Path, file.Expected })
                {
                    byte[] bytes = pack.ReadFile(path);
                    CoreAssert.True(bytes.Length > 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF, pack.Id + " " + path + " starts with a byte order mark");
                    for (int i = 0; i < bytes.Length; i++) if (bytes[i] == 10 && bytes[i - 1] != 13) throw new InvalidOperationException(pack.Id + " " + path + " has a bare LF. Was the checkout converted?");
                }
            }
        }

        private static Task SchemaRejectsAsync(CancellationToken token)
        {
            string command = "{'type':'command','commands':[{'executable':'x'}]}";
            using (JsonDocument schema = Schema())
            {
                Func<PackBuilder, int> count = b =>
                {
                    using (JsonDocument m = JsonDocument.Parse(b.Manifest())) return JsonSchemaValidator.Validate(schema.RootElement, m.RootElement).Count;
                };
                CoreAssert.Equal(0, count(new PackBuilder().Task("t", command)), "a valid pack");
                foreach (PackBuilder b in new PackBuilder[]
                {
                    new PackBuilder(), new PackBuilder { Id = "A B" }.Task("t", command), new PackBuilder { Extra = "'x':1," }.Task("t", command), new PackBuilder().Task("t", "{'type':'magic'}"),
                    new PackBuilder().Task("t", command, ",'timeoutSeconds':0"), new PackBuilder().Task("t", "{'type':'command','commands':[{'executable':'x','timeoutSeconds':7201}]}")
                })
                {
                    CoreAssert.True(count(b) > 0, "schema rejects " + b.Manifest());
                    CoreAssert.True(!b.Load().IsValid, "loader rejects " + b.Manifest());
                }
            }
            return Task.CompletedTask;
        }

        private static Task SettersAsync(CancellationToken token)
        {
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new PackCommand().TimeoutSeconds = 0, "command timeout");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new PackTask().TimeoutSeconds = 86401, "task timeout");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new PackGrader().MaxFalsePositives = -1, "false positives");
            CoreAssert.Throws<ArgumentException>(() => new PackGrader().VerdictTag = " ", "verdict tag");
            CoreAssert.Throws<ArgumentNullException>(() => new TaskPackManifest().Tasks = null!, "tasks");
            CoreAssert.Throws<ArgumentException>(() => new TaskPackManifest().Tasks = new List<PackTask> { null! }, "null task");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new TaskPackEvaluator().ProbeTimeoutSeconds = 0, "probe timeout");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new TaskPackEvaluator().ValidationConcurrency = 65, "concurrency");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new PackEvaluationRequest().DefaultTimeoutSeconds = 0, "default timeout");
            CoreAssert.Throws<ArgumentNullException>(() => new PackEvaluationRequest().Workspaces = null!, "workspaces");
            CoreAssert.True(!new TaskPackEvaluator().AllowCommands, "commands are off by default");
            return Task.CompletedTask;
        }
    }
}
