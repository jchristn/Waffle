namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Packs;
    using Waffle.Server.Core.Authoring;
    using Waffle.Server.Core.Catalog;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Services;

    /// <summary>
    /// Parts of the pack editor that need no server: the text of documents, records and changes of files.
    /// </summary>
    public static class PackEditorTests
    {
        private const string _Suite = "ServerPackEditor";
        private const string _Commented = "// top\n{\n  \"schemaVersion\": \"1.0\", \"id\": \"mine\",\n  \"version\": 3, // three\n  /* name */ \"name\": \"Mine\",\n  \"fixture\": { \"path\": \"fixture\" /* here */ },\n  \"tasks\": [\n    // first\n    { \"id\": \"a\", \"title\": \"A\", /* why */ \"prompt\": \"Do a.\" },\n    // second\n    { \"id\": \"b\", \"title\": \"B\", \"prompt\": \"Do b.\" },\n    { \"id\": \"c\" }, // third\n  ],\n}\n";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Parts of the pack editor", new List<TestCaseDescriptor>
            {
                Case("Text", "A change of a document touches one value and keeps comments, order and line endings", Text),
                Case("Fields", "Values at the top are set, added in their place and removed", Fields),
                Case("Unreadable", "Broken documents are refused and odd ones are read", Unreadable),
                Case("RoundTrip", "Every task and pack that ships with Waffle is read and written without a difference", RoundTripAsync),
                Case("Unknown", "Fields that Waffle does not know stay, unless they are to go", Unknown),
                Case("Files", "Changes of files obey the rules of uploads and never leave the pack", Files),
                Case("Copies", "A copied task gets files of its own", Copies),
                Case("Issues", "Problems name the place in a request", Issues),
                Case("Info", "Files are described with their kind and line endings", Info)
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Action run)
        {
            return new TestCaseDescriptor(_Suite, id, name, ct =>
            {
                run();
                return Task.CompletedTask;
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> run)
        {
            return new TestCaseDescriptor(_Suite, id, name, run);
        }

        private static string Print(PackText text)
        {
            return Encoding.UTF8.GetString(text.Bytes);
        }

        private static PackText Parse(string text)
        {
            return PackText.Parse(Encoding.UTF8.GetBytes(text)) ?? throw new InvalidOperationException("The document cannot be read.");
        }

        private static JsonObject Object(string json)
        {
            return (JsonObject)JsonNode.Parse(json)!;
        }

        private static void Text()
        {
            PackText text = Parse(_Commented);
            CoreAssert.True(text.Tasks.Count == 3 && text.Version == 3 && text.HasComments && text.TaskHasComments(0) && !text.TaskHasComments(1), "what it has");
            CoreAssert.Equal(_Commented, Print(text), "nothing changed");
            CoreAssert.Equal(_Commented.Replace("\"version\": 3,", "\"version\": 4,", StringComparison.Ordinal), Print(text.Raise()), "version");
            string b = "{ \"id\": \"b\", \"title\": \"B\", \"prompt\": \"Do b.\" }";
            CoreAssert.Equal(_Commented.Replace(b, "{\n      \"id\": \"b\"\n    }", StringComparison.Ordinal), Print(text.Replace(1, Object("{\"id\":\"b\"}"))), "one task");
            CoreAssert.Equal(_Commented.Replace("{ \"id\": \"c\" }", "{ \"id\": \"c\" },\n    {\n      \"id\": \"d\"\n    }", StringComparison.Ordinal), Print(text.Append(Object("{\"id\":\"d\"}"))), "one more");
            CoreAssert.Equal(_Commented.Replace("\n    " + b + ",", "", StringComparison.Ordinal), Print(text.Remove(1)), "one less");
            PackText turned = text.Reorder(new int[] { 2, 0, 1 });
            CoreAssert.Equal("c a b", String.Join(" ", turned.Tasks.Select(t => t.GetProperty("id").GetString())), "order");
            CoreAssert.Equal(_Commented, Print(turned.Reorder(new int[] { 1, 2, 0 })), "and back");
            CoreAssert.Throws<ArgumentException>(() => text.Reorder(new int[] { 0, 1 }), "a task is missing");
            CoreAssert.Throws<ArgumentException>(() => text.Reorder(new int[] { 0, 1, 1 }), "a task twice");
            // Windows files and a byte order mark stay what they are.
            string windows = "\uFEFF" + _Commented.Replace("\n", "\r\n", StringComparison.Ordinal);
            string changed = Print(Parse(windows).Append(Object("{\"id\":\"d\"}")).Raise());
            CoreAssert.True(changed.StartsWith('\uFEFF') && !changed.Replace("\r\n", "", StringComparison.Ordinal).Contains('\n', StringComparison.Ordinal), "line endings");
            CoreAssert.Equal("[]", Parse("{\"tasks\":[{\"id\":\"a\"}]}").Remove(0).Root.GetProperty("tasks").GetRawText(), "the last task");
            CoreAssert.Equal(1000000, Parse("{\"version\":1000000}").Raise().Version, "the highest version");
        }

        private static void Fields()
        {
            PackText text = Parse(_Commented);
            string domain = Print(text.Set("domain", JsonValue.Create("code")));
            CoreAssert.True(domain.Contains("\"name\": \"Mine\",\n  \"domain\": \"code\",\n  \"fixture\"", StringComparison.Ordinal), "behind the name: " + domain);
            CoreAssert.Equal(_Commented, Print(text.Set("domain", JsonValue.Create("code")).Set("domain", null)), "added and removed");
            CoreAssert.Equal(_Commented, Print(text.Set("verdicts", null)), "nothing to remove");
            PackText empty = Parse("{}").Set("name", JsonValue.Create("x")).Set("id", JsonValue.Create("y")).Append(Object("{\"id\":\"a\"}")).Raise();
            CoreAssert.Equal("id name version tasks", String.Join(" ", empty.Root.EnumerateObject().Select(p => p.Name)), "their place");
            CoreAssert.Equal(2, Parse("{\"id\":\"1\",\"id\":\"2\"}").Set("id", JsonValue.Create("3")).Root.EnumerateObject().Count(), "the last of two counts");
            PackText made = PackText.Create("my-pack", "My \"pack\"", "fixture");
            CoreAssert.True(made.Version == 1 && made.Tasks.Count == 0 && made.Root.GetProperty("name").GetString() == "My \"pack\"", "a new one");
        }

        private static void Unreadable()
        {
            foreach (string text in new string[] { "", "x", "[]", "1", "{", "{\"tasks\":{}}", "{\"tasks\":3}" }) CoreAssert.True(PackText.Parse(Encoding.UTF8.GetBytes(text)) == null, "unreadable: " + text);
            CoreAssert.True(PackText.Parse(new byte[] { (byte)'{', (byte)'"', 0xFF, (byte)'"', (byte)':', (byte)'1', (byte)'}' }) == null, "no text");
            CoreAssert.Equal(3, Parse("{\"tasks\":[1,null,[]]}").Tasks.Count, "entries that are no tasks");
            PackJson.Read<PackTaskDefinition>(JsonDocument.Parse("{\"prompt\":3}").RootElement, out string? wrong);
            CoreAssert.True(wrong != null && wrong.Contains("prompt", StringComparison.Ordinal), "a wrong type: " + wrong);
            PackJson.Read<PackTaskDefinition>(JsonDocument.Parse("[]").RootElement, out wrong);
            CoreAssert.True(wrong != null, "no object");
        }

        private static async Task RoundTripAsync(CancellationToken ct)
        {
            int count = 0;
            foreach (TaskPack pack in await TaskPackLoader.LoadAllAsync(Path.Combine(RepoPaths.FindRoot()!, "packs"), ct).ConfigureAwait(false))
            {
                CoreAssert.True(pack.IsValid && pack.Problems.Count == 0, pack.Id + " is valid");
                PackText text = PackText.Parse(pack.ReadFile(TaskPack.ManifestFileName))!;
                PackDefinition values = PackJson.Read<PackDefinition>(text.Root, out string? error);
                CoreAssert.True(error == null, pack.Id + ": " + error);
                JsonObject same = PackJson.Write(values, text.Root, false);
                CoreAssert.True(JsonNode.DeepEquals(same, TestText.Plain(text.Root)), pack.Id + " is the same");
                foreach (JsonElement json in text.Tasks)
                {
                    PackTaskDefinition task = PackJson.Read<PackTaskDefinition>(json, out error);
                    CoreAssert.True(error == null, pack.Id + ": " + error);
                    // Also without the old value, so nothing was kept only because nobody understood it.
                    CoreAssert.True(JsonNode.DeepEquals(PackJson.Write(task, null, true), TestText.Plain(json)), pack.Id + "/" + task.Id + " is the same");
                    count++;
                }
            }
            CoreAssert.True(count >= 83, "tasks: " + count);
        }

        private static void Unknown()
        {
            JsonElement old = JsonDocument.Parse("{\"x\":1,\"id\":\"a\",\"grader\":{\"y\":[2],\"type\":\"command\",\"commands\":[{\"executable\":\"one\",\"z\":3},{\"executable\":\"two\"}]},\"toolchain\":[]}").RootElement;
            PackTaskDefinition task = PackJson.Read<PackTaskDefinition>(old, out string? error);
            CoreAssert.True(error == null && task.Toolchain!.Count == 0, "read");
            task.Title = "T";
            task.Grader!.Commands![0].Executable = "three";
            CoreAssert.Equal("{\"x\":1,\"id\":\"a\",\"grader\":{\"y\":[2],\"type\":\"command\",\"commands\":[{\"executable\":\"three\",\"z\":3},{\"executable\":\"two\"}]},\"toolchain\":[],\"title\":\"T\"}", PackJson.Write(task, old, false).ToJsonString(), "kept");
            string clean = PackJson.Write(task, old, true).ToJsonString();
            CoreAssert.True(!clean.Contains("\"x\"", StringComparison.Ordinal) && !clean.Contains("\"z\"", StringComparison.Ordinal), "removed: " + clean);
            // An entry that has an id takes its unknown fields along when it moves.
            old = JsonDocument.Parse("{\"grader\":{\"type\":\"seededSet\",\"seeded\":[{\"id\":\"a\",\"q\":1},{\"id\":\"b\",\"q\":2}]}}").RootElement;
            task = PackJson.Read<PackTaskDefinition>(old, out error);
            task.Grader!.Seeded!.Reverse();
            CoreAssert.Equal("{\"grader\":{\"type\":\"seededSet\",\"seeded\":[{\"id\":\"b\",\"q\":2},{\"id\":\"a\",\"q\":1}]}}", PackJson.Write(task, old, false).ToJsonString(), "moved");
        }

        private static FileSet Set(params string[] paths)
        {
            return FileSet.Stored(paths.Select(p => new KeyValuePair<string, byte[]>(p, Encoding.UTF8.GetBytes(p))), 1000);
        }

        private static void Files()
        {
            FileSet files = Set("a.txt", "f/b.txt", TaskPack.ManifestFileName);
            FileSet changed = files.With(new List<PackFileEdit> { new PackFileEdit { Path = "c.txt", From = "a.txt" }, new PackFileEdit { Path = "a.txt", Delete = true }, new PackFileEdit { Path = "d.bin", Content = "AAE=", Encoding = "base64" } }, TaskPack.ManifestFileName);
            CoreAssert.Equal("c.txt d.bin f/b.txt " + TaskPack.ManifestFileName, String.Join(" ", changed.Files.Keys), "renamed and written");
            CoreAssert.True(Encoding.UTF8.GetString(changed.Files["c.txt"]) == "a.txt" && changed.Files["d.bin"].Length == 2 && files.Files.Count == 3, "contents, and the old set stays");
            CoreAssert.True(files.With(new List<PackFileEdit> { new PackFileEdit { Path = "a.txt", Delete = true }, new PackFileEdit { Path = "A.txt", From = "a.txt" } }, TaskPack.ManifestFileName).Files.ContainsKey("A.txt"), "only the case changes");
            foreach (string path in new string[] { "../x", "/x", "a/../../x", "c:\\x", "c:x", "a\\b", "a//b", "./a", "a/./b", "a/..", "a.", "a /b", "x\ny", "x\0", "nul|", "a.txt/b", "A.TXT", "", TaskPack.ManifestFileName, "WAFFLE-pack.json", new string('x', 513) })
            {
                ServerException error = CoreAssert.Throws<ServerException>(() => files.With(new List<PackFileEdit> { new PackFileEdit { Path = path, Content = "x" } }, TaskPack.ManifestFileName), "path " + path);
                CoreAssert.Equal(ErrorCodes.UploadInvalid, error.Code, path);
            }
            CoreAssert.Throws<ServerException>(() => files.With(new List<PackFileEdit> { new PackFileEdit { Path = "x" } }, "p"), "no content");
            CoreAssert.Throws<ServerException>(() => files.With(new List<PackFileEdit> { new PackFileEdit { Path = "x", Content = "%", Encoding = "base64" } }, "p"), "no base64");
            CoreAssert.Throws<ServerException>(() => files.With(new List<PackFileEdit> { new PackFileEdit { Path = "x", From = "gone" } }, "p"), "nothing to copy");
            CoreAssert.Throws<ServerException>(() => files.With(new List<PackFileEdit> { new PackFileEdit { Path = "gone", Delete = true } }, "p"), "nothing to delete");
            CoreAssert.Throws<ServerException>(() => files.With(new List<PackFileEdit> { new PackFileEdit { Path = "x", Content = new string('x', 1000) } }, "p"), "too large");
            CoreAssert.Equal(PackProblemCodes.PathUnsafe, new PackContent(new Pack(), files.With(new List<PackFileEdit> { new PackFileEdit { Path = "f/.git/config", Content = "x" } }, TaskPack.ManifestFileName)).Issues.First(i => i.Error.Parameters.TryGetValue("path", out string? p) && p == "f/.git/config").Code, "a reserved folder");
        }

        private static void Copies()
        {
            string manifest = "{\"tasks\":[{\"id\":\"a\",\"setup\":\"tasks/a/setup\",\"attachments\":[\"tasks/a/x.md\",\"shared.md\"],\"grader\":{\"type\":\"command\",\"overlay\":\"tasks/a/setup\",\"commands\":[]},\"reference\":{\"overlay\":\"tasks/a/good\"}},{\"id\":\"b\",\"attachments\":[\"shared.md\"]}]}";
            FileSet files = FileSet.Stored(new Dictionary<string, byte[]> { { TaskPack.ManifestFileName, Encoding.UTF8.GetBytes(manifest) }, { "tasks/a/setup/1", new byte[1] }, { "tasks/a/x.md", new byte[1] }, { "tasks/a/good/2", new byte[1] }, { "shared.md", new byte[1] }, { "tasks/left/old", new byte[1] } }, 100000);
            PackContent content = new PackContent(new Pack(), files);
            CoreAssert.Equal("tasks/a/good/2 tasks/a/setup/1 tasks/a/x.md", String.Join(" ", content.OwnFilesOf(0)), "files of one task");
            PackTaskDefinition task = PackJson.Read<PackTaskDefinition>(content.Text!.Tasks[0], out _);
            PackTaskFiles moved = new PackTaskFiles(content, 0, "new");
            moved.Move(task);
            CoreAssert.True(task.Setup == "tasks/new/setup" && task.Grader!.Overlay == "tasks/new/setup" && task.Reference!.Overlay == "tasks/new/good" && String.Join(" ", task.Attachments!) == "tasks/new/x.md shared.md" && moved.Edits.Count == 3, "paths of the copy");
            task = PackJson.Read<PackTaskDefinition>(content.Text.Tasks[0], out _);
            new PackTaskFiles(content, 0, "left").Move(task);
            CoreAssert.Equal("tasks/left-files-2/setup", task.Setup, "a folder that is there already is not used");
        }

        private static void Issues()
        {
            PackContent content = new PackContent(new Pack(), FileSet.Stored(new Dictionary<string, byte[]> { { TaskPack.ManifestFileName, Encoding.UTF8.GetBytes("{\"schemaVersion\":\"1.0\",\"id\":\"BAD\",\"tasks\":[{\"id\":\"a\",\"grader\":{\"type\":\"rubric\",\"outputSchema\":{\"type\":\"what\"}}}]}") } }, 100000));
            Dictionary<string, string> found = content.Issues.GroupBy(i => i.Error.Field).ToDictionary(g => g.Key, g => g.First().Code);
            CoreAssert.Equal(PackProblemCodes.IdInvalid, found["pack.id"], "a value");
            CoreAssert.Equal(PackProblemCodes.Required, found["task.title"], "a task");
            CoreAssert.Equal(PackProblemCodes.AnswerFormInvalid, found["task.grader.outputSchemaJson"], "the form of an answer");
            CoreAssert.True(content.Issues.All(i => PackProblemCodes.All.Contains(i.Code)), "codes");
        }

        private static void Info()
        {
            PackContent content = new PackContent(new Pack(), FileSet.Stored(new Dictionary<string, byte[]> { { "bin", new byte[] { 0, 1 } }, { "latin", new byte[] { 0xE4 } }, { "crlf", Encoding.UTF8.GetBytes("\uFEFFa\r\nb\r\n") }, { "lf", Encoding.UTF8.GetBytes("a\n") }, { "mixed", Encoding.UTF8.GetBytes("a\r\nb\n") }, { "empty", Array.Empty<byte>() } }, 1000));
            CoreAssert.True(!content.Info("bin").Text && !content.Info("latin").Text && content.Info("empty").Text, "kinds");
            CoreAssert.True(content.Info("crlf").ByteOrderMark && !content.Info("lf").ByteOrderMark, "byte order mark");
            CoreAssert.Equal("crlf lf mixedLines noLines", String.Join(" ", new string[] { "crlf", "lf", "mixed", "empty" }.Select(p => content.Info(p).LineEnding)), "line endings");
        }
    }
}
