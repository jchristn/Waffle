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
    using Test.Shared.Packs;
    using Test.Shared.Runner;
    using Test.Shared.Server.Support;
    using Touchstone.Core;
    using Waffle.Packs;
    using Waffle.Runner.Policy;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Authoring;
    using Waffle.Server.Core.Catalog;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Services;
    using TaskResult = Waffle.Server.Core.Models.TaskResult;

    /// <summary>
    /// Reading, changing, checking and copying task packs over HTTP and MCP, and what a change means for runners and runs.
    /// </summary>
    public static class PackEditorApiTests
    {
        private const string _Task = "{\"title\":\"Say hello\",\"prompt\":\"Say hello.\",\"grader\":{\"type\":\"seededSet\",\"matchAnywhere\":true,\"seeded\":[{\"id\":\"hello\",\"keywords\":[\"hello\"]}]}}";
        private const string _Manifest = "// Mine\n{\n  \"schemaVersion\": \"1.0\", \"id\": \"mine\", \"name\": \"Mine\", \"version\": 3, // three\n  \"fixture\": { \"path\": \"fixture\" },\n  \"toolchain\": [ { \"name\": \"git\", \"executable\": \"git\", \"arguments\": [\"--version\"] } ],\n  \"tasks\": [\n    // the first\n    { \"id\": \"one\", \"title\": \"One\", \"prompt\": \"Do one.\", \"setup\": \"tasks/one/setup\", \"grader\": { \"type\": \"command\", \"commands\": [ { \"executable\": \"git\", \"arguments\": [\"status\"] } ] } },\n    { \"id\": \"two\", \"title\": \"Two\", \"prompt\": \"Do two.\", \"grader\": { \"type\": \"command\", \"commands\": [ { \"executable\": \"git\" } ] } }\n  ]\n}\n";

        /// <summary>
        /// The suite for one database.
        /// </summary>
        /// <param name="kind">Database.</param>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite(TestDatabaseEnum kind)
        {
            ApiSuite suite = new ApiSuite("ServerPackEditorApi", "Pack editor routes", kind);
            suite.Settings["WAFFLE_REST_MAX_UPLOAD_BYTES"] = "3000000";
            suite.Add("Life", "An empty pack gets tasks and files, which are changed, moved, copied and deleted", LifeAsync);
            suite.Add("Shipped", "Every pack of Waffle is shown, protected and copied byte for byte, and each task of the copies can be stored", ShippedAsync);
            suite.Add("Text", "A change keeps comments and unknown fields and raises the version", TextAsync);
            suite.Add("Conflicts", "Nobody overwrites what somebody else stored", ConflictsAsync);
            suite.Add("Race", "Of several changes at once one wins, and new tasks all find their place", RaceAsync);
            suite.Add("Refused", "Wrong requests are refused with the place of each problem, and nothing is stored", RefusedAsync);
            suite.Add("Repair", "A broken pack is shown and repaired step by step", RepairAsync);
            suite.Add("Check", "A draft is tried, an answer is compared, and no command is started", CheckAsync);
            suite.Add("Size", "A pack stays within the upload limit", SizeAsync);
            suite.Add("Tenants", "Packs of another tenant do not exist, and viewers read only", TenantsAsync);
            suite.Add("Archive", "A downloaded pack has the hash of the pack and can be uploaded again", ArchiveAsync);
            suite.Add("Trace", "Every change is in the audit log and reaches listeners", TraceAsync);
            suite.Add("Tools", "The MCP tools do the same", ToolsAsync);
            suite.Add("Approval", "A changed pack needs a new approval, and results keep the hash of what ran", ApprovalAsync);
            return suite.Build();
        }

        private static JsonObject Definition(string? prompt = null)
        {
            JsonObject ret = (JsonObject)JsonNode.Parse(_Task)!;
            if (prompt != null) ret["prompt"] = prompt;
            return ret;
        }

        private static async Task<PackDetail> PackAsync(ServerHost host, CancellationToken ct, params string[] files)
        {
            List<object> sent = new List<object>();
            for (int i = 0; i < files.Length; i += 2) sent.Add(new { path = files[i], content = files[i + 1] });
            string id = await SampleWorld.IdAsync(host.Admin, "packs", new { name = "pack " + Guid.NewGuid().ToString("N"), files = sent }, ct).ConfigureAwait(false);
            return await ReadAsync(host, id, ct).ConfigureAwait(false);
        }

        private static Task<PackDetail> MineAsync(ServerHost host, CancellationToken ct)
        {
            return PackAsync(host, ct, TaskPack.ManifestFileName, _Manifest, "fixture/a.txt", "a", "tasks/one/setup/b.txt", "b");
        }

        private static async Task<PackDetail> ReadAsync(ServerHost host, string id, CancellationToken ct)
        {
            return (await host.Viewer.GetAsync("/api/v1/packs/" + id + "/detail", ct).ConfigureAwait(false)).Expect(200).As<PackDetail>();
        }

        private static async Task<string> FileAsync(ServerHost host, string id, string path, CancellationToken ct)
        {
            PackDetail pack = await ReadAsync(host, id, ct).ConfigureAwait(false);
            return Encoding.UTF8.GetString((await host.Viewer.GetAsync("/api/v1/packs/" + id + "/files/" + pack.Files.Single(f => f.Path == path).Id, ct).ConfigureAwait(false)).Expect(200).Bytes);
        }

        private static string Tasks(PackDetail pack)
        {
            return String.Join(" ", pack.Tasks.Select(t => t.Id));
        }

        private static async Task LifeAsync(ServerHost host, CancellationToken ct)
        {
            PackDetail pack = await PackAsync(host, ct).ConfigureAwait(false);
            string path = "/api/v1/packs/" + pack.Id;
            CoreAssert.True(!pack.Valid && pack.Editable && pack.Version == 1 && pack.Tasks.Count == 0 && pack.Files.Count == 2 && pack.Commands.Count == 0 && pack.Problems.Single().Code == PackProblemCodes.ListEmpty, "an empty pack: " + ServerJson.Serialize(pack));
            PackTaskDetail made = (await host.Admin.PostAsync(path + "/tasks", new { task = Definition() }, ct).ConfigureAwait(false)).Expect(201).As<PackTaskDetail>();
            CoreAssert.True(made.Id == "say-hello" && made.PackVersion == 2 && made.Editable && made.Index == 0 && made.Problems.Count == 0, "the first task");
            JsonObject second = Definition("Fix it.");
            second["setup"] = "tasks/say-hello-2/start";
            made = (await host.Admin.PostAsync(path + "/tasks", new { packHash = made.PackHash, task = second, files = new object[] { new { path = "tasks/say-hello-2/start/x.txt", content = "x\r\n" } } }, ct).ConfigureAwait(false)).Expect(201).As<PackTaskDetail>();
            CoreAssert.True(made.Id == "say-hello-2" && made.OwnFiles.Single() == "tasks/say-hello-2/start/x.txt" && made.Files.Count == 1, "a task with a file");
            pack = await ReadAsync(host, pack.Id, ct).ConfigureAwait(false);
            CoreAssert.True(pack.Valid && pack.Version == 3 && pack.PackHash == made.PackHash && pack.Files.Single(f => f.Path.EndsWith("x.txt", StringComparison.Ordinal)).LineEnding == PackLineEndings.Crlf, "valid now");
            second["setup"] = null;
            made = (await host.Admin.PutAsync(path + "/tasks/say-hello-2", new { packHash = pack.PackHash, task = second }, ct).ConfigureAwait(false)).Expect(200).As<PackTaskDetail>();
            CoreAssert.True(made.Files.Count == 0 && made.PackVersion == 4 && made.Task.Setup == null, "the file is no longer used");
            string hash = made.PackHash;
            made = (await host.Admin.PutAsync(path + "/tasks/say-hello-2", new { packHash = hash, task = second }, ct).ConfigureAwait(false)).Expect(200).As<PackTaskDetail>();
            CoreAssert.True(made.PackHash == hash && made.PackVersion == 4, "the same again is no change");
            pack = (await host.Admin.PutAsync(path + "/detail", new { packHash = hash, taskOrder = new string[] { "say-hello-2", "say-hello" }, name = "Turned " + pack.Id, description = "d", files = new object[] { new { path = "fixture/moved.txt", from = "tasks/say-hello-2/start/x.txt" }, new { path = "tasks/say-hello-2/start/x.txt", delete = true } } }, ct).ConfigureAwait(false)).Expect(200).As<PackDetail>();
            CoreAssert.True(Tasks(pack) == "say-hello-2 say-hello" && pack.Version == 5 && pack.Name == "Turned " + pack.Id && pack.Description == "d" && pack.Files.Any(f => f.Path == "fixture/moved.txt") && pack.Files.Count == 3, "order, name and files in one change");
            string readme = pack.Files.Single(f => f.Path == "fixture/README.md").Id;
            made = (await host.Admin.PostAsync(path + "/tasks/say-hello/copy", new { title = "Gr\u00fc\u00dfe an alle!" }, ct).ConfigureAwait(false)).Expect(201).As<PackTaskDetail>();
            CoreAssert.True(made.Id == "gru-e-an-alle" && made.Index == 2 && made.Task.Prompt == "Say hello.", "a copy: " + made.Id);
            CoreAssert.Equal(readme, (await ReadAsync(host, pack.Id, ct).ConfigureAwait(false)).Files.Single(f => f.Path == "fixture/README.md").Id, "a file keeps its id");
            Pack record = (await host.Viewer.GetAsync(path, ct).ConfigureAwait(false)).Expect(200).As<Pack>();
            CoreAssert.True(record.TaskCount == 3 && record.Version == "6" && record.Hash == made.PackHash && record.Valid && !record.BuiltIn, "the record");
            foreach (string id in new string[] { "say-hello", "say-hello-2", made.Id })
            {
                pack = await ReadAsync(host, pack.Id, ct).ConfigureAwait(false);
                (await host.Admin.DeleteAsync(path + "/tasks/" + id + "?packHash=" + pack.PackHash + "&deleteFiles=true", ct).ConfigureAwait(false)).Expect(204);
            }
            pack = await ReadAsync(host, pack.Id, ct).ConfigureAwait(false);
            CoreAssert.True(!pack.Valid && pack.Tasks.Count == 0 && pack.Version == 9 && pack.Editable, "empty again");
            (await host.Admin.GetAsync(path + "/tasks/say-hello", ct).ConfigureAwait(false)).Fails(404, "notFound");
            (await host.Admin.DeleteAsync(path, ct).ConfigureAwait(false)).Expect(204);
            (await host.Admin.GetAsync(path + "/detail", ct).ConfigureAwait(false)).Fails(404, "notFound");
        }

        private static async Task ShippedAsync(ServerHost host, CancellationToken ct)
        {
            List<TaskPack> packs = await TaskPackLoader.LoadAllAsync(Path.Combine(RepoPaths.FindRoot()!, "packs"), ct).ConfigureAwait(false);
            EnumerationResult<Pack> list = (await host.Viewer.GetAsync("/api/v1/packs?origin=builtIn", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Pack>>();
            CoreAssert.True(list.TotalRecords == packs.Count && packs.Count >= 9 && list.Objects.All(p => p.BuiltIn && p.Valid && p.TenantId == ""), "packs of Waffle: " + list.TotalRecords);
            CoreAssert.True((await host.Viewer.GetAsync("/api/v1/packs?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Pack>>().Objects.All(p => !p.BuiltIn), "own ones by default");
            CoreAssert.Equal(1L, (await host.Viewer.GetAsync("/api/v1/packs?origin=builtIn&search=workbench", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Pack>>().TotalRecords, "search");
            foreach (Pack record in list.Objects)
            {
                string path = "/api/v1/packs/" + record.Id;
                TaskPack pack = packs.Single(p => RunnerPackFiles.Sha256(p) == record.Hash);
                PackDetail detail = await ReadAsync(host, record.Id, ct).ConfigureAwait(false);
                CoreAssert.True(!detail.Editable && detail.EditBlock == PackEditBlocks.BuiltIn && detail.Problems.Count == 0 && detail.Tasks.Count == pack.Manifest.Tasks.Count && detail.Files.Count == pack.Files.Count, record.Name);
                CoreAssert.Equal(String.Join("\n", pack.Commands()), String.Join("\n", detail.Commands), "the commands that a person approves");
                PackFileInfo file = detail.Files[detail.Files.Count / 2];
                CoreAssert.True((await host.Viewer.GetAsync(path + "/files/" + file.Id, ct).ConfigureAwait(false)).Expect(200).Bytes.SequenceEqual(pack.ReadFile(file.Path)), "content of " + file.Path);
                (await host.Admin.PutAsync(path + "/detail", new { packHash = record.Hash, name = "x" }, ct).ConfigureAwait(false)).Fails(409, "builtIn");
                (await host.System.PostAsync(path + "/tasks", new { task = Definition() }, ct).ConfigureAwait(false)).Fails(409, "builtIn");
                (await host.Admin.PutAsync(path, new { name = "x" }, ct).ConfigureAwait(false)).Fails(409, "builtIn");
                (await host.Admin.DeleteAsync(path, ct).ConfigureAwait(false)).Fails(409, "builtIn");
                Pack copy = (await host.Admin.PostAsync(path + "/copy", new { name = "copy of " + record.Id }, ct).ConfigureAwait(false)).Expect(201).As<Pack>();
                CoreAssert.True(copy.Hash == record.Hash && copy.Valid && !copy.BuiltIn && copy.TenantId == host.Admin.TenantId, "the copy has the same hash");
                detail = await ReadAsync(host, copy.Id, ct).ConfigureAwait(false);
                foreach (PackTaskDetail task in detail.Tasks)
                {
                    PackTaskDetail same = (await host.Admin.PutAsync("/api/v1/packs/" + copy.Id + "/tasks/" + task.Id, new { packHash = detail.PackHash, task = task.Task }, ct).ConfigureAwait(false)).Expect(200).As<PackTaskDetail>();
                    CoreAssert.Equal(detail.PackHash, same.PackHash, "storing what was read changes nothing in " + task.Id);
                    CoreAssert.True((await CheckAsync(host, new { packId = copy.Id, taskId = task.Id, task = task.Task }, ct).ConfigureAwait(false)).Warnings.All(w => w.Code == PackWarnings.JudgeNeeded), task.Id + " has no warnings");
                }
                PackTaskDetail twice = (await host.Admin.PostAsync("/api/v1/packs/" + copy.Id + "/tasks/" + detail.Tasks[0].Id + "/copy", new { }, ct).ConfigureAwait(false)).Expect(201).As<PackTaskDetail>();
                CoreAssert.True(twice.Files.Count == detail.Tasks[0].Files.Count && twice.OwnFiles.Count == twice.Files.Count && twice.Id != detail.Tasks[0].Id, "a copied task has its own files");
            }
        }

        private static async Task<PackCheckResponse> CheckAsync(ServerHost host, object request, CancellationToken ct)
        {
            return (await host.Viewer.PostAsync("/api/v1/packs/check", request, ct).ConfigureAwait(false)).Expect(200).As<PackCheckResponse>();
        }

        private static async Task TextAsync(ServerHost host, CancellationToken ct)
        {
            string manifest = _Manifest.Replace("\"title\": \"One\",", "\"title\": \"One\", \"mystery\": 7,", StringComparison.Ordinal);
            PackDetail pack = await PackAsync(host, ct, TaskPack.ManifestFileName, manifest, "fixture/a.txt", "a", "tasks/one/setup/b.txt", "b").ConfigureAwait(false);
            CoreAssert.True(!pack.Valid && pack.Tasks[0].Problems.Single().Code == PackProblemCodes.FieldUnknown && pack.Tasks[0].Editable && !pack.Tasks[0].HasComments, "a field that nobody knows");
            string path = "/api/v1/packs/" + pack.Id;
            PackTaskDefinition two = pack.Tasks[1].Task;
            two.Prompt = "Do two, please.";
            PackTaskDetail changed = (await host.Admin.PutAsync(path + "/tasks/two", new { packHash = pack.PackHash, task = two }, ct).ConfigureAwait(false)).Expect(200).As<PackTaskDetail>();
            string text = await FileAsync(host, pack.Id, TaskPack.ManifestFileName, ct).ConfigureAwait(false);
            int start = manifest.IndexOf("{ \"id\": \"two\"", StringComparison.Ordinal);
            CoreAssert.True(text.StartsWith(manifest.Substring(0, start).Replace("\"version\": 3,", "\"version\": 4,", StringComparison.Ordinal), StringComparison.Ordinal) && text.EndsWith("}\n  ]\n}\n", StringComparison.Ordinal), "everything else stays: " + text);
            PackTaskDefinition one = pack.Tasks[0].Task;
            one.Prompt = "Do one, please.";
            changed = (await host.Admin.PutAsync(path + "/tasks/one", new { packHash = changed.PackHash, task = one }, ct).ConfigureAwait(false)).Expect(200).As<PackTaskDetail>();
            CoreAssert.True((await FileAsync(host, pack.Id, TaskPack.ManifestFileName, ct).ConfigureAwait(false)).Contains("\"mystery\": 7", StringComparison.Ordinal), "the unknown field stays");
            changed = (await host.Admin.PutAsync(path + "/tasks/one", new { packHash = changed.PackHash, task = one, removeUnknown = true }, ct).ConfigureAwait(false)).Expect(200).As<PackTaskDetail>();
            pack = await ReadAsync(host, pack.Id, ct).ConfigureAwait(false);
            CoreAssert.True(pack.Valid && pack.Version == 6 && changed.PackHash == pack.PackHash, "a person removed it");
            pack.Pack.Domain = "code";
            pack = (await host.Admin.PutAsync(path + "/detail", new { packHash = pack.PackHash, pack = pack.Pack }, ct).ConfigureAwait(false)).Expect(200).As<PackDetail>();
            text = await FileAsync(host, pack.Id, TaskPack.ManifestFileName, ct).ConfigureAwait(false);
            CoreAssert.True(text.Contains("\"version\": 7,\n  \"domain\": \"code\", // three", StringComparison.Ordinal) && text.StartsWith("// Mine", StringComparison.Ordinal), "one value: " + text);
        }

        private static async Task ConflictsAsync(ServerHost host, CancellationToken ct)
        {
            PackDetail pack = await MineAsync(host, ct).ConfigureAwait(false);
            string path = "/api/v1/packs/" + pack.Id;
            PackTaskDetail other = (await host.Admin.PostAsync(path + "/tasks", new { task = Definition() }, ct).ConfigureAwait(false)).Expect(201).As<PackTaskDetail>();
            (await host.Admin.PutAsync(path + "/tasks/one", new { packHash = pack.PackHash, task = pack.Tasks[0].Task }, ct).ConfigureAwait(false)).Fails(409, "conflict", "packHash", "changed");
            (await host.Admin.PutAsync(path + "/detail", new { packHash = pack.PackHash, pack = pack.Pack }, ct).ConfigureAwait(false)).Fails(409, "conflict", "packHash", "changed");
            (await host.Admin.PostAsync(path + "/tasks", new { packHash = pack.PackHash, task = Definition() }, ct).ConfigureAwait(false)).Fails(409, "conflict", "packHash", "changed");
            (await host.Admin.PostAsync(path + "/tasks/one/copy", new { packHash = pack.PackHash }, ct).ConfigureAwait(false)).Fails(409, "conflict", "packHash", "changed");
            (await host.Admin.DeleteAsync(path + "/tasks/one?packHash=" + pack.PackHash, ct).ConfigureAwait(false)).Fails(409, "conflict", "packHash", "changed");
            // A new name says nothing about the files, so it does not disturb an open editor.
            (await host.Admin.PutAsync(path, new { name = "named " + pack.Id }, ct).ConfigureAwait(false)).Expect(200);
            (await host.Admin.DeleteAsync(path + "/tasks/one?packHash=" + other.PackHash, ct).ConfigureAwait(false)).Expect(204);
            pack = await ReadAsync(host, pack.Id, ct).ConfigureAwait(false);
            CoreAssert.True(Tasks(pack) == "two say-hello" && pack.Name == "named " + pack.Id && pack.Files.Any(f => f.Path == "tasks/one/setup/b.txt"), "files stay unless they are to go");
        }

        private static async Task RaceAsync(ServerHost host, CancellationToken ct)
        {
            PackDetail pack = await MineAsync(host, ct).ConfigureAwait(false);
            string path = "/api/v1/packs/" + pack.Id;
            List<ApiReply> replies = (await Task.WhenAll(Enumerable.Range(0, 6).Select(i =>
            {
                JsonObject task = (JsonObject)JsonNode.Parse(ServerJson.Serialize(pack.Tasks[0].Task))!;
                task["prompt"] = "Attempt " + i;
                return host.Admin.PutAsync(path + "/tasks/one", new { packHash = pack.PackHash, task }, ct);
            })).ConfigureAwait(false)).ToList();
            CoreAssert.True(replies.Count(r => r.Status == 200) == 1 && replies.Count(r => r.Status == 409) == 5, "one wins: " + String.Join(" ", replies.Select(r => r.Status)));
            foreach (ApiReply reply in await Task.WhenAll(Enumerable.Range(0, 5).Select(i => host.Admin.PostAsync(path + "/tasks", new { task = Definition("New " + i) }, ct))).ConfigureAwait(false)) reply.Expect(201);
            pack = await ReadAsync(host, pack.Id, ct).ConfigureAwait(false);
            CoreAssert.True(pack.Tasks.Count == 7 && pack.Tasks.Select(t => t.Id).Distinct().Count() == 7 && pack.Tasks.Select(t => t.Task.Prompt).Distinct().Count() == 7 && pack.Valid && pack.Version == 9, "all of them: " + Tasks(pack));
        }

        private static async Task RefusedAsync(ServerHost host, CancellationToken ct)
        {
            PackDetail pack = await MineAsync(host, ct).ConfigureAwait(false);
            string path = "/api/v1/packs/" + pack.Id;
            (await host.Admin.PostAsync(path + "/tasks", new { }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "task", "required");
            (await host.Admin.PostAsync(path + "/tasks", new { task = new { } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "task.prompt", PackProblemCodes.Required);
            JsonObject wrong = Definition();
            wrong["id"] = "one";
            (await host.Admin.PostAsync(path + "/tasks", new { task = wrong }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "task.id", PackProblemCodes.UsedTwice, "value", "one");
            wrong["id"] = "../x";
            (await host.Admin.PostAsync(path + "/tasks", new { task = wrong }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "task.id", PackProblemCodes.IdInvalid);
            wrong = Definition();
            wrong["setup"] = "../../etc";
            wrong["grader"] = JsonNode.Parse("{\"type\":\"command\",\"commands\":[{\"executable\":\"/bin/sh\"},{\"executable\":\"..\\\\x\",\"timeoutSeconds\":7201}]}");
            (await host.Admin.PostAsync(path + "/tasks", new { task = wrong }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "task.grader.commands[1].timeoutSeconds", "outOfRange");
            wrong["grader"]!["commands"]![1]!["timeoutSeconds"] = 7200;
            ErrorResponse several = (await host.Admin.PostAsync(path + "/tasks", new { task = wrong }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "task.setup", PackProblemCodes.PathUnsafe, "value", "../../etc");
            CoreAssert.True(several.Fields.Count(f => f.Code == PackProblemCodes.ProgramPath) == 2 && several.Fields.Any(f => f.Field == "task.grader.commands[1].executable"), "each problem has its place");
            wrong = Definition();
            wrong["mystery"] = 1;
            (await host.Admin.PostAsync(path + "/tasks", new { task = wrong }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "task.mystery", "unknown");
            wrong = Definition();
            wrong["grader"] = JsonNode.Parse("{\"type\":\"rubric\",\"rubric\":\"fixture/a.txt\",\"outputSchemaJson\":\"{\"}");
            (await host.Admin.PostAsync(path + "/tasks", new { task = wrong }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "task.grader.outputSchemaJson", PackProblemCodes.AnswerFormInvalid);
            foreach (string file in new string[] { "../x", "/etc/passwd", "a/../../x", "c:\\x", "a\\..\\x", "waffle-pack.json", "WAFFLE-PACK.JSON" })
                (await host.Admin.PostAsync(path + "/tasks", new { task = Definition(), files = new object[] { new { path = file, content = "x" } } }, ct).ConfigureAwait(false)).Fails(400, "uploadInvalid", "files");
            (await host.Admin.PutAsync(path + "/detail", new { packHash = pack.PackHash, files = new object[] { new { path = ".git/config", content = "x" } } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "files", PackProblemCodes.PathUnsafe, "path", ".git/config");
            // A file that another task needs.
            (await host.Admin.PutAsync(path + "/detail", new { packHash = pack.PackHash, files = new object[] { new { path = "tasks/one/setup/b.txt", delete = true } } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "tasks.one.setup", PackProblemCodes.FolderMissing, "task", "one");
            (await host.Admin.PutAsync(path + "/detail", new { packHash = pack.PackHash, files = new object[] { new { path = "gone", delete = true } } }, ct).ConfigureAwait(false)).Fails(400, "uploadInvalid", "files", "notFound", "path", "gone");
            (await host.Admin.PutAsync(path + "/detail", new { packHash = pack.PackHash, pack = new { id = "mine", name = "Mine", fixture = new { path = "gone" } } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "pack.fixture.path", PackProblemCodes.FolderMissing);
            foreach (string[] order in new string[][] { new string[] { "one" }, new string[] { "one", "one" }, new string[] { "one", "three" } })
                (await host.Admin.PutAsync(path + "/detail", new { packHash = pack.PackHash, taskOrder = order }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "taskOrder", "invalid");
            (await host.Admin.PutAsync(path + "/detail", new { name = "x" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "packHash", "required");
            (await host.Admin.PutAsync(path + "/tasks/one", new { task = Definition() }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "packHash", "required");
            (await host.Admin.PutAsync(path + "/tasks/gone", new { packHash = pack.PackHash, task = Definition() }, ct).ConfigureAwait(false)).Fails(404, "notFound");
            (await host.Admin.DeleteAsync(path + "/tasks/one", ct).ConfigureAwait(false)).Fails(400, "validationFailed", "packHash", "required");
            (await host.Admin.DeleteAsync(path + "/tasks/one?packHash=" + pack.PackHash + "&deleteFiles=perhaps", ct).ConfigureAwait(false)).Fails(400, "validationFailed", "deleteFiles", "invalid");
            (await host.Viewer.PostAsync("/api/v1/packs/check", new { }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "task", "required");
            CoreAssert.Equal(pack.PackHash, (await ReadAsync(host, pack.Id, ct).ConfigureAwait(false)).PackHash, "nothing was stored");
        }

        private static async Task RepairAsync(ServerHost host, CancellationToken ct)
        {
            string broken = _Manifest.Replace("\"executable\": \"git\" }", "\"executable\": \"/bin/git\" }", StringComparison.Ordinal).Replace("\"id\": \"mine\"", "\"id\": \"MINE\"", StringComparison.Ordinal);
            PackDetail pack = await PackAsync(host, ct, TaskPack.ManifestFileName, broken, "fixture/a.txt", "a", "tasks/one/setup/b.txt", "b").ConfigureAwait(false);
            string path = "/api/v1/packs/" + pack.Id;
            CoreAssert.True(!pack.Valid && pack.Editable && pack.Problems.Single().Field == "pack.id" && pack.Tasks[1].Problems.Single().Field == "task.grader.commands[0].executable", "what is wrong");
            PackTaskDefinition one = pack.Tasks[0].Task;
            one.Title = "First";
            PackTaskDetail made = (await host.Admin.PutAsync(path + "/tasks/one", new { packHash = pack.PackHash, task = one }, ct).ConfigureAwait(false)).Expect(200).As<PackTaskDetail>();
            PackTaskDefinition two = pack.Tasks[1].Task;
            (await host.Admin.PutAsync(path + "/tasks/two", new { packHash = made.PackHash, task = two }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "task.grader.commands[0].executable", PackProblemCodes.ProgramPath);
            two.Grader!.Commands![0].Executable = "git";
            made = (await host.Admin.PutAsync(path + "/tasks/two", new { packHash = made.PackHash, task = two }, ct).ConfigureAwait(false)).Expect(200).As<PackTaskDetail>();
            pack.Pack.Id = "mine";
            CoreAssert.True((await host.Admin.PutAsync(path + "/detail", new { packHash = made.PackHash, pack = pack.Pack }, ct).ConfigureAwait(false)).Expect(200).As<PackDetail>().Valid, "repaired");
            // A task that has the wrong form can be deleted, and a document that is none can only be replaced.
            pack = await PackAsync(host, ct, TaskPack.ManifestFileName, _Manifest.Replace("\"Do two.\"", "[2]", StringComparison.Ordinal), "fixture/a.txt", "a", "tasks/one/setup/b.txt", "b").ConfigureAwait(false);
            path = "/api/v1/packs/" + pack.Id;
            CoreAssert.True(pack.Tasks[1].EditBlock == PackEditBlocks.Unreadable && !pack.Tasks[1].Editable && pack.Editable, "a task that cannot be read");
            (await host.Admin.PutAsync(path + "/tasks/two", new { packHash = pack.PackHash, task = Definition() }, ct).ConfigureAwait(false)).Fails(409, "invalidState");
            (await host.Admin.DeleteAsync(path + "/tasks/two?packHash=" + pack.PackHash, ct).ConfigureAwait(false)).Expect(204);
            CoreAssert.True((await ReadAsync(host, pack.Id, ct).ConfigureAwait(false)).Valid, "deleted");
            pack = await PackAsync(host, ct, TaskPack.ManifestFileName, "{ not json", "a", "b").ConfigureAwait(false);
            CoreAssert.True(!pack.Editable && pack.EditBlock == PackEditBlocks.Unreadable && pack.Problems.Single().Code == PackProblemCodes.NotJson && pack.Files.Count == 2, "no JSON");
            (await host.Admin.PostAsync("/api/v1/packs/" + pack.Id + "/tasks", new { task = Definition() }, ct).ConfigureAwait(false)).Fails(409, "invalidState");
            pack = await PackAsync(host, ct, "readme.txt", "no document").ConfigureAwait(false);
            CoreAssert.True(!pack.Editable && pack.Problems.Single().Code == PackProblemCodes.ManifestMissing, "no document");
        }

        private static async Task CheckAsync(ServerHost host, CancellationToken ct)
        {
            string mark = Path.Combine(Path.GetTempPath(), "waffle-" + Guid.NewGuid().ToString("N"));
            PackDetail pack = await MineAsync(host, ct).ConfigureAwait(false);
            PackCheckResponse found = await CheckAsync(host, new { task = Definition(), reply = "Hello there" }, ct).ConfigureAwait(false);
            CoreAssert.True(found.Valid && found.Reply!.Passed && found.Reply.Matched.Single() == "hello" && found.Warnings.Single().Code == PackWarnings.NoReference, "a good answer: " + ServerJson.Serialize(found));
            found = await CheckAsync(host, new { task = Definition(), packId = pack.Id, reply = "Bye" }, ct).ConfigureAwait(false);
            CoreAssert.True(found.Valid && !found.Reply!.Passed && found.Reply.Missed.Single() == "hello" && found.Reply.Reason.Length > 0, "a bad answer");
            JsonObject answered = Definition();
            answered["reference"] = JsonNode.Parse("{\"output\":\"tasks/x/answer.md\"}");
            found = await CheckAsync(host, new { task = answered, packId = pack.Id, files = new object[] { new { path = "tasks/x/answer.md", content = "Bye." } } }, ct).ConfigureAwait(false);
            CoreAssert.True(found.Valid && found.Warnings.Single().Code == PackWarnings.ReferenceFails, "the solution fails");
            found = await CheckAsync(host, new { task = answered, packId = pack.Id }, ct).ConfigureAwait(false);
            CoreAssert.True(!found.Valid && found.Problems.Single().Code == PackProblemCodes.FileMissing, "the file is not there");
            JsonObject commands = Definition();
            commands["grader"] = new JsonObject { ["type"] = "command", ["commands"] = new JsonArray(new JsonObject { ["executable"] = "touch", ["arguments"] = new JsonArray(mark, "&&", "ls") }, new JsonObject { ["executable"] = "touch " + Path.GetFileName(mark) }) };
            found = await CheckAsync(host, new { task = commands, packId = pack.Id, taskId = "one", reply = "Hello" }, ct).ConfigureAwait(false);
            CoreAssert.True(found.Valid && found.Reply == null, "commands are not compared: " + ServerJson.Serialize(found));
            CoreAssert.True(found.Warnings.Any(w => w.Code == PackWarnings.ShellText && w.Field == "task.grader.commands[0].arguments[1]") && found.Warnings.Any(w => w.Code == PackWarnings.ProgramSpace), "warnings");
            JsonObject values = (JsonObject)JsonNode.Parse(ServerJson.Serialize(pack.Pack))!;
            values["checks"] = new JsonObject { ["build"] = new JsonArray(new JsonObject { ["executable"] = "touch", ["arguments"] = new JsonArray(mark) }) };
            CoreAssert.True((await CheckAsync(host, new { pack = values, packId = pack.Id }, ct).ConfigureAwait(false)).Valid, "values of the pack");
            values["toolchain"] = new JsonArray();
            values["verdicts"] = new JsonArray("two words");
            CoreAssert.Equal("pack.verdicts[0]", (await CheckAsync(host, new { pack = values, packId = pack.Id }, ct).ConfigureAwait(false)).Problems.Single().Field, "a verdict");
            found = await CheckAsync(host, new { packId = pack.Id, files = new object[] { new { path = "../x", content = "x" } } }, ct).ConfigureAwait(false);
            CoreAssert.True(!found.Valid && found.Problems.Single().Code == "unsafePath" && found.Problems[0].Field == "files", "a path outside of the pack");
            (await host.Viewer.PostAsync("/api/v1/packs/check", new { packId = pack.Id, taskId = "gone", task = Definition() }, ct).ConfigureAwait(false)).Fails(404, "notFound");
            CoreAssert.True(!File.Exists(mark), "no command was started");
            CoreAssert.Equal(pack.PackHash, (await ReadAsync(host, pack.Id, ct).ConfigureAwait(false)).PackHash, "nothing was stored");
        }

        private static async Task SizeAsync(ServerHost host, CancellationToken ct)
        {
            PackDetail pack = await MineAsync(host, ct).ConfigureAwait(false);
            string path = "/api/v1/packs/" + pack.Id + "/detail";
            for (int i = 0; i < 2; i++) pack = (await host.Admin.PutAsync(path, new { packHash = pack.PackHash, files = new object[] { new { path = "fixture/large" + i, content = new string('x', 1400000) } } }, ct).ConfigureAwait(false)).Expect(200).As<PackDetail>();
            (await host.Admin.PutAsync(path, new { packHash = pack.PackHash, files = new object[] { new { path = "fixture/large2", content = new string('x', 1400000) } } }, ct).ConfigureAwait(false)).Fails(400, "uploadInvalid", "files");
            CoreAssert.Equal(pack.PackHash, (await ReadAsync(host, pack.Id, ct).ConfigureAwait(false)).PackHash, "nothing was stored");
            (await host.Admin.PutAsync(path, new { packHash = pack.PackHash, files = new object[] { new { path = "fixture/large1", delete = true } } }, ct).ConfigureAwait(false)).Expect(200);
        }

        private static async Task TenantsAsync(ServerHost host, CancellationToken ct)
        {
            PackDetail pack = await MineAsync(host, ct).ConfigureAwait(false);
            string path = "/api/v1/packs/" + pack.Id;
            foreach (ApiClient client in new ApiClient[] { host.OtherAdmin, host.OtherViewer })
            {
                foreach (string end in new string[] { "/detail", "/tasks/one", "/archive" }) (await client.GetAsync(path + end, ct).ConfigureAwait(false)).Fails(404, "notFound");
                (await client.PostAsync("/api/v1/packs/check", new { packId = pack.Id, task = Definition() }, ct).ConfigureAwait(false)).Fails(404, "notFound");
                CoreAssert.True(!(await client.GetAsync("/api/v1/packs?origin=all&maxResults=1000", ct).ConfigureAwait(false)).Expect(200).Text.Contains(pack.Id, StringComparison.Ordinal), "not in the list");
            }
            foreach (ApiClient client in new ApiClient[] { host.OtherAdmin, host.Viewer })
            {
                int status = client == host.Viewer ? 403 : 404;
                (await client.PutAsync(path + "/detail", new { packHash = pack.PackHash, name = "x" }, ct).ConfigureAwait(false)).Expect(status);
                (await client.PostAsync(path + "/tasks", new { task = Definition() }, ct).ConfigureAwait(false)).Expect(status);
                (await client.PutAsync(path + "/tasks/one", new { packHash = pack.PackHash, task = Definition() }, ct).ConfigureAwait(false)).Expect(status);
                (await client.DeleteAsync(path + "/tasks/one?packHash=" + pack.PackHash, ct).ConfigureAwait(false)).Expect(status);
                (await client.PostAsync(path + "/tasks/one/copy", new { }, ct).ConfigureAwait(false)).Expect(status);
                (await client.PostAsync(path + "/copy", new { }, ct).ConfigureAwait(false)).Expect(status);
            }
            (await host.Viewer.GetAsync(path + "/tasks/one", ct).ConfigureAwait(false)).Expect(200);
            (await host.System.PostAsync(path + "/tasks", new { task = Definition() }, ct).ConfigureAwait(false)).Expect(201);
            Pack copy = (await host.System.PostAsync(path + "/copy", new { name = "by the system " + pack.Id }, ct).ConfigureAwait(false)).Expect(201).As<Pack>();
            CoreAssert.Equal(host.Admin.TenantId, copy.TenantId, "a copy stays in the tenant");
            (await host.Admin.PostAsync(path + "/copy", new { name = copy.Name }, ct).ConfigureAwait(false)).Fails(409, "conflict", "name");
            string shipped = (await host.Admin.GetAsync("/api/v1/packs?origin=builtIn", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Pack>>().Objects[0].Id;
            (await host.System.PostAsync("/api/v1/packs/" + shipped + "/copy", new { name = "s" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "tenantId", "required");
            CoreAssert.Equal(host.OtherAdmin.TenantId, (await host.System.PostAsync("/api/v1/packs/" + shipped + "/copy?tenantId=" + host.OtherAdmin.TenantId, new { name = "s" }, ct).ConfigureAwait(false)).Expect(201).As<Pack>().TenantId, "the chosen tenant");
        }

        private static async Task ArchiveAsync(ServerHost host, CancellationToken ct)
        {
            string shipped = (await host.Admin.GetAsync("/api/v1/packs?origin=builtIn&search=python", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Pack>>().Objects[0].Id;
            foreach (string id in new string[] { shipped, (await MineAsync(host, ct).ConfigureAwait(false)).Id })
            {
                ApiReply reply = (await host.Viewer.GetAsync("/api/v1/packs/" + id + "/archive", ct).ConfigureAwait(false)).Expect(200);
                CoreAssert.True(reply.Headers["content-disposition"].Contains(".zip", StringComparison.Ordinal), "a file name");
                Pack again = (await host.Admin.PostAsync("/api/v1/packs/upload?name=again-" + id, reply.Bytes, ct).ConfigureAwait(false)).Expect(201).As<Pack>();
                CoreAssert.Equal((await ReadAsync(host, id, ct).ConfigureAwait(false)).PackHash, again.Hash, "the same files");
            }
        }

        private static async Task TraceAsync(ServerHost host, CancellationToken ct)
        {
            PackDetail pack = await MineAsync(host, ct).ConfigureAwait(false);
            string path = "/api/v1/packs/" + pack.Id;
            PackTaskDetail made = (await host.Admin.PostAsync(path + "/tasks", new { task = Definition() }, ct).ConfigureAwait(false)).Expect(201).As<PackTaskDetail>();
            made = (await host.Admin.PutAsync(path + "/tasks/" + made.Id, new { packHash = made.PackHash, task = Definition("Again") }, ct).ConfigureAwait(false)).Expect(200).As<PackTaskDetail>();
            (await host.Admin.DeleteAsync(path + "/tasks/" + made.Id + "?packHash=" + made.PackHash, ct).ConfigureAwait(false)).Expect(204);
            List<AuditEvent> audit = (await host.Admin.PostAsync("/api/v1/audit-events/enumerate", new { eventType = "packUpdated", maxResults = 100 }, ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<AuditEvent>>().Objects;
            CoreAssert.Equal(3, audit.Count(a => a.ResourceId == pack.Id && a.UserId == host.Admin.UserId), "audit entries");
        }

        private static async Task ToolsAsync(ServerHost host, CancellationToken ct)
        {
            using McpTestClient admin = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
            string pack = (await admin.CallAsync("waffle_create_pack", new { name = "by a tool" }, ct).ConfigureAwait(false)).Good().Json.GetProperty("id").GetString()!;
            JsonObject task = Definition();
            task["attachments"] = new JsonArray("tasks/x/note.md");
            (await admin.CallAsync("waffle_create_pack_task", new { packId = pack, task }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, "task.attachments[0]", PackProblemCodes.FileMissing);
            Dictionary<string, string> files = new Dictionary<string, string> { { "tasks/x/note.md", "A note." } };
            CoreAssert.True((await admin.CallAsync("waffle_check_pack", new { packId = pack, task, files, reply = "hello" }, ct).ConfigureAwait(false)).Good().Json.GetProperty("reply").GetProperty("passed").GetBoolean(), "check");
            JsonElement made = (await admin.CallAsync("waffle_create_pack_task", new { packId = pack, task, files }, ct).ConfigureAwait(false)).Good().Json;
            string id = made.GetProperty("id").GetString()!;
            CoreAssert.Equal("A note.", (await admin.CallAsync("waffle_get_pack_file", new { packId = pack, path = "tasks/x/note.md" }, ct).ConfigureAwait(false)).Good().Json.GetProperty("text").GetString(), "a file");
            (await admin.CallAsync("waffle_get_pack_file", new { packId = pack, path = "../x" }, ct).ConfigureAwait(false)).Fails(ErrorCodes.NotFound);
            string hash = (await admin.CallAsync("waffle_get_pack_task", new { packId = pack, taskId = id }, ct).ConfigureAwait(false)).Good().Json.GetProperty("packHash").GetString()!;
            JsonElement changed = (await admin.CallAsync("waffle_update_pack_task", new { packId = pack, taskId = id, packHash = hash, task = Definition("New"), removeFiles = new string[] { "tasks/x/note.md" } }, ct).ConfigureAwait(false)).Good().Json;
            (await admin.CallAsync("waffle_update_pack_task", new { packId = pack, taskId = id, packHash = hash, task = Definition() }, ct).ConfigureAwait(false)).Fails(ErrorCodes.Conflict, "packHash");
            CoreAssert.Equal("New", changed.GetProperty("task").GetProperty("prompt").GetString(), "changed");
            (await admin.CallAsync("waffle_copy_pack_task", new { packId = pack, taskId = id, title = "Other" }, ct).ConfigureAwait(false)).Good();
            hash = (await admin.CallAsync("waffle_get_pack", new { packId = pack }, ct).ConfigureAwait(false)).Good().Json.GetProperty("packHash").GetString()!;
            hash = (await admin.CallAsync("waffle_update_pack", new { packId = pack, packHash = hash, taskOrder = new string[] { "other", id } }, ct).ConfigureAwait(false)).Good().Json.GetProperty("packHash").GetString()!;
            (await admin.CallAsync("waffle_delete_pack_task", new { packId = pack, taskId = "other", packHash = hash, deleteFiles = true }, ct).ConfigureAwait(false)).Good();
            CoreAssert.Equal(id, Tasks(await ReadAsync(host, pack, ct).ConfigureAwait(false)), "what is left");
            (await admin.CallAsync("waffle_copy_pack", new { packId = pack, name = "copied by a tool" }, ct).ConfigureAwait(false)).Good();
            CoreAssert.True((await admin.CallAsync("waffle_enumerate_packs", new { origin = "builtIn" }, ct).ConfigureAwait(false)).Good().Json.GetProperty("totalRecords").GetInt64() >= 9, "packs of Waffle");
            using McpTestClient system = await McpTestClient.ConnectAsync(host.System, ct).ConfigureAwait(false);
            (await system.CallAsync("waffle_create_pack", new { name = "of the system" }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, "tenantId");
            CoreAssert.Equal(host.OtherAdmin.TenantId, (await system.CallAsync("waffle_create_pack", new { name = "of the system", tenantId = host.OtherAdmin.TenantId }, ct).ConfigureAwait(false)).Good().Json.GetProperty("tenantId").GetString(), "the chosen tenant");
            (await system.CallAsync("waffle_create_pack", new { name = "x", tenantId = "ten_gone" }, ct).ConfigureAwait(false)).Fails(ErrorCodes.TenantNotFound);
            (await admin.CallAsync("waffle_copy_pack", new { packId = pack, name = "x", tenantId = host.OtherAdmin.TenantId }, ct).ConfigureAwait(false)).Fails(ErrorCodes.TenantNotFound);
            using McpTestClient viewer = await McpTestClient.ConnectAsync(host.Viewer, ct).ConfigureAwait(false);
            (await viewer.CallAsync("waffle_get_pack", new { packId = pack }, ct).ConfigureAwait(false)).Good();
            CoreAssert.True((await viewer.CallAsync("waffle_create_pack", new { name = "x" }, ct).ConfigureAwait(false)).IsError, "a viewer writes nothing");
        }

        private static async Task ApprovalAsync(ServerHost host, CancellationToken ct)
        {
            // Without a shell there is no command to run.
            if (!PackBuilder.HasShell) return;
            string root = RunnerFixture.TempFolder();
            string folder = Path.Combine(root, "pack");
            string go = Path.Combine(root, "go");
            Directory.CreateDirectory(root);
            PackBuilder builder = new PackBuilder();
            builder.Task("a", "{'type':'command','commands':[" + PackBuilder.Sh("grep -q done value.txt") + "]}");
            string hash = builder.Save(folder);
            try
            {
                await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "approves", null, ct, p =>
                {
                    p.Commands = new List<RunnerCommandRule> { new RunnerCommandRule { Name = "worker", Executable = "sh", Arguments = new List<string> { "-c", "read x; case \"$x\" in *\"Do a.\"*) echo working > '" + go + ".seen'; while [ ! -e '" + go + "' ]; do sleep 0.05; done; echo done > value.txt;; esac; echo ready" } } };
                    p.Packs = new List<RunnerPackRule> { new RunnerPackRule { Name = "mine", Path = folder, Sha256 = hash } };
                }).ConfigureAwait(false);
                string id = await RunnerPackApiTests.UploadAsync(host, folder, hash, ct).ConfigureAwait(false);
                PackDetail pack = await ReadAsync(host, id, ct).ConfigureAwait(false);
                CoreAssert.True(pack.Approvals.Single().RunnerId == machine.Id && pack.Approvals[0].PackName == "mine", "who approved it");
                CoreAssert.True(!(await host.OtherViewer.GetAsync("/api/v1/packs?origin=all", ct).ConfigureAwait(false)).Expect(200).Text.Contains(machine.Id, StringComparison.Ordinal), "another tenant");
                string subject = await SampleWorld.IdAsync(host.Admin, "subjects", new { name = "approved worker", access = "command", command = "worker" }, ct).ConfigureAwait(false);
                object request = new { subjectId = subject, runnerId = machine.Id, steps = new string[] { "packs" }, packIds = new string[] { id }, settings = new { trials = 1 } };
                Run run = (await host.Admin.PostAsync("/api/v1/runs", request, ct).ConfigureAwait(false)).Expect(201).As<Run>();
                for (int i = 0; i < 1200 && !File.Exists(go + ".seen"); i++) await Task.Delay(25, ct).ConfigureAwait(false);
                CoreAssert.True(File.Exists(go + ".seen"), "the agent works");
                // Changed in the middle of the run.
                PackTaskDefinition task = pack.Tasks[0].Task;
                task.Prompt = "Do something else.";
                PackTaskDetail changed = (await host.Admin.PutAsync("/api/v1/packs/" + id + "/tasks/a", new { packHash = pack.PackHash, task }, ct).ConfigureAwait(false)).Expect(200).As<PackTaskDetail>();
                await File.WriteAllTextAsync(go, "", ct).ConfigureAwait(false);
                await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
                TaskResult result = (await host.Viewer.GetAsync("/api/v1/runs/" + run.Id + "/tasks", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<TaskResult>>().Objects.Single();
                CoreAssert.True(result.PackId == id && result.PackHash == "sha256:" + hash && result.PackHash != "sha256:" + changed.PackHash, "the result names the pack and the files that ran: " + ServerJson.Serialize(result));
                pack = await ReadAsync(host, id, ct).ConfigureAwait(false);
                CoreAssert.True(pack.PackHash == changed.PackHash && pack.Approvals.Count == 0, "nobody approved the new files");
                (await host.Admin.PostAsync("/api/v1/runs", request, ct).ConfigureAwait(false)).Expect(409);
                // A copy of the approved files is the same pack for a runner. One of Waffle is not run as it is.
                string shipped = (await host.Admin.GetAsync("/api/v1/packs?origin=builtIn", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Pack>>().Objects[0].Id;
                (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, steps = new string[] { "packs" }, packIds = new string[] { shipped } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "packIds", "invalid");
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }
    }
}
