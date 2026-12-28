namespace Waffle.Server.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.IO.Compression;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Packs;
    using Waffle.Runner.Policy;
    using Waffle.Server.Core.Authoring;
    using Waffle.Server.Core.Catalog;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Runners;
    using TaskResult = Waffle.Packs.TaskResult;

    /// <summary>
    /// Task packs for people: reading, changing, trying and copying them. It never starts a command of a pack. A changed pack
    /// has another hash, so every runner has to approve it like a new one.
    /// </summary>
    public sealed class PackService
    {
        private const int _Attempts = 10;
        private const int _MaxProblems = 100;
        private const string _Fixture = "fixture";
        private static readonly string[] _ShellWords = new string[] { "&&", "||", "|", ";", ">", ">>", "<", "2>&1", "&" };
        private static readonly DateTimeOffset _ArchiveTime = new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);
        private readonly CatalogService _Catalog;
        private readonly RunnerHub _Hub;
        // Commands stay forbidden, which is the default. Only texts are compared.
        private readonly TaskPackEvaluator _Evaluator = new TaskPackEvaluator { AllowCommands = false };

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="catalog">Packs.</param>
        /// <param name="hub">Connected runners, to show who approved a pack.</param>
        public PackService(CatalogService catalog, RunnerHub hub)
        {
            _Catalog = Require.NotNull(catalog, nameof(catalog));
            _Hub = Require.NotNull(hub, nameof(hub));
        }

        /// <summary>Read a pack for people.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Pack.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Pack.</returns>
        public async Task<PackDetail> ReadAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(id, nameof(id));
            return Detail(caller, await _Catalog.PackContentAsync(caller, id, token).ConfigureAwait(false));
        }

        /// <summary>Read a task.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Pack.</param>
        /// <param name="taskId">Task.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task<PackTaskDetail> ReadTaskAsync(Caller caller, string id, string taskId, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(id, nameof(id));
            Require.NotNull(taskId, nameof(taskId));
            PackContent content = await _Catalog.PackContentAsync(caller, id, token).ConfigureAwait(false);
            return TaskDetail(content, Find(content, taskId));
        }

        /// <summary>Read a file with its text.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Pack.</param>
        /// <param name="path">Path in the pack.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>File.</returns>
        public async Task<PackFileContent> ReadFileAsync(Caller caller, string id, string path, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(id, nameof(id));
            Require.NotNull(path, nameof(path));
            byte[] content = await BytesAsync(caller, id, path, token).ConfigureAwait(false);
            string? text = content.Length > TestLimits.MaxText ? null : PackContent.Decode(content);
            return new PackFileContent { Path = path, SizeBytes = content.LongLength, Text = text != null && text.StartsWith('\uFEFF') ? text.Substring(1) : text };
        }

        /// <summary>Read the bytes of a file.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Pack.</param>
        /// <param name="path">Path in the pack.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Bytes.</returns>
        public async Task<byte[]> BytesAsync(Caller caller, string id, string path, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(id, nameof(id));
            Require.NotNull(path, nameof(path));
            PackContent content = await _Catalog.PackContentAsync(caller, id, token).ConfigureAwait(false);
            return content.Files.Files.TryGetValue(path, out byte[]? ret) ? ret : throw ServerException.NotFound("file", path);
        }

        /// <summary>Pack a pack into a zip file, for the computer of a runner.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Pack.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Name without an extension, and the bytes of the archive.</returns>
        public async Task<KeyValuePair<string, byte[]>> ArchiveAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(id, nameof(id));
            PackContent content = await _Catalog.PackContentAsync(caller, id, token).ConfigureAwait(false);
            string name = NewIds.Slug(content.Loaded.Manifest.Id.Length > 0 ? content.Loaded.Manifest.Id : content.Pack.Name, "pack");
            using MemoryStream ret = new MemoryStream();
            using (ZipArchive zip = new ZipArchive(ret, ZipArchiveMode.Create, true))
            {
                foreach (KeyValuePair<string, byte[]> file in content.Files.Files)
                {
                    ZipArchiveEntry entry = zip.CreateEntry(name + "/" + file.Key, CompressionLevel.Optimal);
                    // The same pack always gives the same archive.
                    entry.LastWriteTime = _ArchiveTime;
                    Stream target = await entry.OpenAsync(token).ConfigureAwait(false);
                    await using (target.ConfigureAwait(false)) await target.WriteAsync(file.Value, token).ConfigureAwait(false);
                }
            }
            return new KeyValuePair<string, byte[]>(name, ret.ToArray());
        }

        /// <summary>Copy a pack into the tenant of the caller, byte for byte, so that an approval of a runner counts for the copy too.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Pack, also one that ships with Waffle.</param>
        /// <param name="request">Name.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The new pack.</returns>
        public async Task<Pack> CopyAsync(Caller caller, string id, PackCopyRequest request, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(request, nameof(request));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            PackContent content = await _Catalog.PackContentAsync(caller, id, token).ConfigureAwait(false);
            string? description = content.Pack.Description;
            return await _Catalog.CreatePackAsync(caller, Input.Text(request.Name, "name", false) ?? content.Pack.Name, description?.Length > 1024 ? description.Substring(0, 1024) : description, content.Files, content.Pack.BuiltIn ? null : content.Pack.TenantId, token).ConfigureAwait(false);
        }

        /// <summary>Change what is no task: values, order of the tasks and files.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Pack.</param>
        /// <param name="request">Changes and the hash of the pack they are based on.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Pack.</returns>
        public async Task<PackDetail> UpdateAsync(Caller caller, string id, PackChangeRequest request, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(id, nameof(id));
            Require.NotNull(request, nameof(request));
            PackContent old = await OwnAsync(caller, id, token).ConfigureAwait(false);
            Current(old, request.PackHash);
            PackContent changed = request.Files == null ? old : old.With(old.Files.With(request.Files, TaskPack.ManifestFileName));
            if (request.Pack != null || request.TaskOrder != null) changed = changed.With(Order(Values(Document(changed), request.Pack, request.RemoveUnknown), request.TaskOrder));
            changed = Raise(old, changed);
            Demand(old, changed, request.Pack != null, null);
            string name = Input.Keep(request.Name, old.Pack.Name, "name");
            string? description = Input.KeepOptional(request.Description, old.Pack.Description);
            if (changed == old && name == old.Pack.Name && description == old.Pack.Description) return Detail(caller, old);
            return Detail(caller, await _Catalog.StoreAsync(caller, old, changed, name, description, token).ConfigureAwait(false));
        }

        /// <summary>Add a task at the end.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Pack.</param>
        /// <param name="request">Task and its files.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public Task<PackTaskDetail> CreateTaskAsync(Caller caller, string id, PackTaskRequest request, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(id, nameof(id));
            Require.NotNull(request, nameof(request));
            string? wanted = String.IsNullOrWhiteSpace(request.Task?.Id) ? null : request.Task.Id;
            return AppendAsync(caller, id, request.PackHash, old =>
            {
                PackTaskDefinition task = Definition(request.Task);
                // Made again for each attempt, because somebody else may have taken the id meanwhile.
                task.Id = wanted ?? NewId(old, task.Title);
                return With(old, request.Files).With(Document(old).Append(Write(task, null, false)));
            }, token);
        }

        /// <summary>Copy a task to the end of the same pack. Files that only it has are copied with it.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Pack.</param>
        /// <param name="taskId">Task.</param>
        /// <param name="request">Title.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The new task.</returns>
        public Task<PackTaskDetail> CopyTaskAsync(Caller caller, string id, string taskId, PackTaskCopyRequest request, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(id, nameof(id));
            Require.NotNull(taskId, nameof(taskId));
            Require.NotNull(request, nameof(request));
            return AppendAsync(caller, id, request.PackHash, old =>
            {
                int index = Find(old, taskId);
                PackTaskDefinition task = Readable(old, index);
                task.Title = Input.Text(request.Title, "title", false) ?? task.Title;
                task.Id = NewId(old, task.Title);
                PackTaskFiles files = new PackTaskFiles(old, index, task.Id);
                files.Move(task);
                return With(old, files.Edits).With(Document(old).Append(Write(task, Document(old).Tasks[index], false)));
            }, token);
        }

        /// <summary>Change a task.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Pack.</param>
        /// <param name="taskId">Task.</param>
        /// <param name="request">Task, its files and the hash of the pack they are based on.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task<PackTaskDetail> UpdateTaskAsync(Caller caller, string id, string taskId, PackTaskRequest request, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(id, nameof(id));
            Require.NotNull(taskId, nameof(taskId));
            Require.NotNull(request, nameof(request));
            PackContent old = await OwnAsync(caller, id, token).ConfigureAwait(false);
            int index = Find(old, taskId);
            PackTaskDefinition task = Definition(request.Task);
            Current(old, request.PackHash);
            Readable(old, index);
            task.Id = taskId;
            PackContent changed = Raise(old, Replace(With(old, request.Files), index, task, request.RemoveUnknown));
            Demand(old, changed, false, index);
            if (changed != old) changed = await _Catalog.StoreAsync(caller, old, changed, old.Pack.Name, old.Pack.Description, token).ConfigureAwait(false);
            return TaskDetail(changed, Find(changed, taskId));
        }

        /// <summary>Delete a task. The last one can go too, and then no run can use the pack.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Pack.</param>
        /// <param name="taskId">Task.</param>
        /// <param name="packHash">Hash of the pack as the caller read it. Null is refused.</param>
        /// <param name="deleteFiles">Whether files that only this task uses are deleted too.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task DeleteTaskAsync(Caller caller, string id, string taskId, string? packHash, bool deleteFiles, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(id, nameof(id));
            Require.NotNull(taskId, nameof(taskId));
            PackContent old = await OwnAsync(caller, id, token).ConfigureAwait(false);
            int index = Find(old, taskId);
            Current(old, packHash);
            List<PackFileEdit>? files = deleteFiles ? old.OwnFilesOf(index).ConvertAll(f => new PackFileEdit { Path = f, Delete = true }) : null;
            PackContent changed = Raise(old, With(old, files).With(Document(old).Remove(index)));
            Demand(old, changed, false, null);
            await _Catalog.StoreAsync(caller, old, changed, old.Pack.Name, old.Pack.Description, token).ConfigureAwait(false);
        }

        /// <summary>Try a pack or a task without storing it. Nothing of it is started.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="request">Draft, and an answer to compare.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>What was found.</returns>
        public async Task<PackCheckResponse> CheckAsync(Caller caller, PackCheckRequest request, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(request, nameof(request));
            if (request.Pack == null && request.Task == null && request.Files == null) throw ServerException.Invalid("task", "required", "`task`, `pack` or `files` is required.");
            PackContent old = request.PackId != null ? await _Catalog.PackContentAsync(caller, request.PackId, token).ConfigureAwait(false) : new PackContent(new Pack { Id = "none", Name = "none" }, Empty("pack", Int64.MaxValue));
            PackCheckResponse ret = new PackCheckResponse();
            PackContent changed;
            int? index = null;
            try
            {
                changed = With(old, request.Files);
                PackText text = Values(Document(changed), request.Pack, false);
                if (request.Task != null)
                {
                    PackTaskDefinition task = request.Task;
                    index = request.TaskId == null ? -1 : Find(old, request.TaskId);
                    if (index >= 0) task.Id = request.TaskId;
                    else if (String.IsNullOrWhiteSpace(task.Id)) task.Id = NewId(old, task.Title);
                    text = index < 0 ? text.Append(Write(task, null, false)) : text.Replace(index.Value, Write(task, text.Tasks[index.Value], false));
                    if (index < 0) index = text.Tasks.Count - 1;
                }
                changed = changed.With(text);
            }
            catch (ServerException e) when ((e.Code == ErrorCodes.UploadInvalid || e.Code == ErrorCodes.ValidationFailed) && e.Fields.Count > 0)
            {
                ret.Problems.AddRange(e.Fields);
                return ret;
            }
            ret.Problems = Refusals(old, changed, request.Pack != null, index).Take(_MaxProblems).ToList();
            ret.Valid = ret.Problems.Count < 1;
            ret.Warnings = Warnings(changed, request.Pack != null, index).Take(_MaxProblems).ToList();
            // A draft that cannot be stored may still compare texts, as long as its own checks are complete.
            if (index == null || changed.Loaded.Manifest.Tasks.Count <= index || changed.Issues.Any(i => i.Task == index && i.Code != PackProblemCodes.FieldUnknown)) return ret;
            PackTask loaded = changed.Loaded.Manifest.Tasks[index.Value];
            if (loaded.Grader.Type != PackGraderTypeEnum.SeededSet || loaded.Grader.VerdictReader != null) return ret;
            if (request.Reply != null) ret.Reply = await GradeAsync(loaded, changed, request.Reply, token).ConfigureAwait(false);
            if (loaded.Reference?.Output == null) return ret;
            PackReplyResult solution = await GradeAsync(loaded, changed, PackContent.Decode(changed.Loaded.ReadFile(loaded.Reference.Output)) ?? "", token).ConfigureAwait(false);
            if (!solution.Passed) ret.Warnings.Insert(0, Warning(PackIssue.TaskField + ".reference.output", PackWarnings.ReferenceFails, "The answer of the solution does not pass: " + solution.Reason, "reason", solution.Reason));
            return ret;
        }

        /// <summary>
        /// Files of a new pack without tasks.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <param name="maxBytes">Largest total size, 1 or more.</param>
        /// <returns>Files.</returns>
        internal static FileSet Empty(string name, long maxBytes)
        {
            Require.NotBlank(name, nameof(name));
            Require.Range(maxBytes, 1L, Int64.MaxValue, nameof(maxBytes));
            // The format wants a folder that has a file.
            return FileSet.Stored(new List<KeyValuePair<string, byte[]>>
            {
                new KeyValuePair<string, byte[]>(TaskPack.ManifestFileName, PackText.Create(NewIds.Slug(name, "pack"), name, _Fixture).Bytes),
                new KeyValuePair<string, byte[]>(_Fixture + "/README.md", Encoding.UTF8.GetBytes("# " + name.Replace('\n', ' ') + "\n"))
            }, maxBytes);
        }

        /// <summary>
        /// The error for a pack that is not the one the caller read.
        /// </summary>
        /// <returns>Error.</returns>
        internal static ServerException Changed()
        {
            const string message = "The pack changed since you read it. Read it again and repeat your change.";
            return new ServerException(ErrorCodes.Conflict, message).Field("packHash", "changed", message);
        }

        private async Task<PackContent> OwnAsync(Caller caller, string id, CancellationToken token)
        {
            return await _Catalog.PackContentAsync(caller.Scope, await _Catalog.OwnPackAsync(caller, id, token).ConfigureAwait(false), token).ConfigureAwait(false);
        }

        private async Task<PackTaskDetail> AppendAsync(Caller caller, string id, string? hash, Func<PackContent, PackContent> change, CancellationToken token)
        {
            for (int attempt = 1; ; attempt++)
            {
                PackContent old = await OwnAsync(caller, id, token).ConfigureAwait(false);
                if (hash != null && hash != old.Pack.Hash) throw Changed();
                PackContent changed = Raise(old, change(old));
                int index = changed.Text!.Tasks.Count - 1;
                Demand(old, changed, false, index);
                try
                {
                    PackContent stored = await _Catalog.StoreAsync(caller, old, changed, old.Pack.Name, old.Pack.Description, token).ConfigureAwait(false);
                    string made = changed.TaskId(index)!;
                    int place = stored.IndexOf(made);
                    return place < 0 ? TaskDetail(changed, index) : TaskDetail(stored, place);
                }
                catch (ServerException e) when (e.Code == ErrorCodes.Conflict && hash == null && attempt < _Attempts)
                {
                    // A new task is not based on what somebody else stored meanwhile, so it goes behind it.
                }
            }
        }

        private static PackContent With(PackContent content, List<PackFileEdit>? files)
        {
            return files == null || files.Count < 1 ? content : content.With(content.Files.With(files, TaskPack.ManifestFileName));
        }

        private static PackText Document(PackContent content)
        {
            return content.Text ?? throw ServerException.InvalidState(PackEditBlocks.Unreadable, "The file " + TaskPack.ManifestFileName + " of this pack cannot be read, so it cannot be changed here. Upload the files again.");
        }

        // One more for each stored change. The same files are no change.
        private static PackContent Raise(PackContent old, PackContent changed)
        {
            return changed.Files.Hash == old.Files.Hash ? old : changed.Text == null ? changed : changed.With(changed.Text.Raise());
        }

        private static int Find(PackContent content, string taskId)
        {
            int ret = content.IndexOf(taskId);
            return ret < 0 ? throw ServerException.NotFound("task", taskId) : ret;
        }

        private static PackTaskDefinition Readable(PackContent content, int index)
        {
            PackTaskDefinition ret = PackJson.Read<PackTaskDefinition>(content.Text!.Tasks[index], out string? error);
            return error == null ? ret : throw ServerException.InvalidState(PackEditBlocks.Unreadable, "The stored text of this task cannot be read, so it can only be deleted: " + error);
        }

        private static PackTaskDefinition Definition(PackTaskDefinition? task)
        {
            return task ?? throw ServerException.Invalid("task", "required", "`task` is required.");
        }

        private static string NewId(PackContent content, string? title)
        {
            HashSet<string?> taken = new HashSet<string?>(Enumerable.Range(0, content.Text?.Tasks.Count ?? 0).Select(content.TaskId));
            return NewIds.Free(NewIds.Slug(title ?? "", "task"), "", taken.Contains);
        }

        private static JsonObject Write(PackTaskDefinition task, JsonElement? old, bool removeUnknown)
        {
            try
            {
                return PackJson.Write(task, old, removeUnknown);
            }
            catch (JsonException)
            {
                throw ServerException.Invalid(PackIssue.TaskField + ".grader.outputSchemaJson", PackProblemCodes.AnswerFormInvalid, "The form of the answer is no valid JSON.");
            }
        }

        private static PackContent Replace(PackContent content, int index, PackTaskDefinition task, bool removeUnknown)
        {
            PackText text = Document(content);
            JsonElement old = text.Tasks[index];
            JsonObject now = Write(task, old, removeUnknown);
            return JsonNode.DeepEquals(now, TestText.Plain(old)) ? content : content.With(text.Replace(index, now));
        }

        // Only values that differ are written.
        private static PackText Values(PackText text, PackDefinition? pack, bool removeUnknown)
        {
            if (pack == null) return text;
            JsonObject before = TestText.Plain(text.Root);
            JsonObject known = PackJson.Write(new PackDefinition { Id = "", Name = "", Domain = "", Description = "", Environment = new Dictionary<string, string>(), Fixture = new PackStartFolder(), Toolchain = new List<PackProgram>(), Checks = new PackCheckCommands(), Verdicts = new List<string>() }, null, true);
            JsonObject now = PackJson.Write(pack, text.Root, removeUnknown);
            PackText ret = text;
            foreach (string name in known.Select(f => f.Key)) if (!JsonNode.DeepEquals(before[name], now[name])) ret = ret.Set(name, now[name]);
            if (!removeUnknown) return ret;
            foreach (string name in before.Select(f => f.Key).Where(n => !known.ContainsKey(n) && n != "$schema" && n != "schemaVersion" && n != "version" && n != "tasks").ToList()) ret = ret.Set(name, null);
            return ret;
        }

        private static PackText Order(PackText text, List<string>? order)
        {
            if (order == null) return text;
            List<string?> ids = text.Tasks.Select(t => TestText.Plain(t, "id")).ToList();
            List<int> places = order.ConvertAll(id => ids.IndexOf(id));
            if (places.Count != ids.Count || places.Contains(-1) || places.Distinct().Count() != places.Count) throw ServerException.Invalid("taskOrder", "invalid", "`taskOrder` must name every task of the pack once.");
            return places.SequenceEqual(Enumerable.Range(0, places.Count)) ? text : text.Reorder(places);
        }

        private static void Current(PackContent content, string? hash)
        {
            if (String.IsNullOrEmpty(hash)) throw ServerException.Invalid("packHash", "required", "`packHash` is required. It is the hash of the pack as you read it.");
            if (hash != content.Pack.Hash) throw Changed();
        }

        private static void Demand(PackContent old, PackContent changed, bool values, int? task)
        {
            List<FieldError> problems = Refusals(old, changed, values, task);
            if (problems.Count < 1) return;
            ServerException ret = new ServerException(ErrorCodes.ValidationFailed, String.Join(" ", problems.Take(3).Select(p => p.Message)));
            ret.Fields.AddRange(problems.Take(_MaxProblems));
            throw ret;
        }

        // The changed part must be right. Elsewhere only new problems count, so that a broken pack can be repaired step by step.
        private static List<FieldError> Refusals(PackContent old, PackContent changed, bool values, int? task)
        {
            HashSet<string> before = new HashSet<string>(old.Issues.Select(i => i.Key(old)), StringComparer.Ordinal);
            List<FieldError> ret = new List<FieldError>();
            foreach (PackIssue issue in changed.Issues)
            {
                // A pack without tasks is one that somebody is still writing.
                if (issue.Error.Field == PackIssue.PackField + ".tasks" && (issue.Code == PackProblemCodes.ListEmpty || issue.Code == PackProblemCodes.Required)) continue;
                bool known = before.Contains(issue.Key(changed));
                bool inside = issue.Task == null ? values && issue.Error.Field != PackIssue.FileField : issue.Task == task;
                if (known && (!inside || issue.Code == PackProblemCodes.FieldUnknown)) continue;
                if (inside || issue.Task == null) ret.Add(issue.Error);
                else
                {
                    // Another task lost something that it needs.
                    string id = changed.TaskId(issue.Task.Value) ?? "";
                    FieldError other = new FieldError { Field = "tasks." + id + issue.Error.Field.Substring(PackIssue.TaskField.Length), Code = issue.Code, Message = "Task " + id + ": " + issue.Error.Message, Parameters = new Dictionary<string, string>(issue.Error.Parameters) };
                    other.Parameters["task"] = id;
                    ret.Add(other);
                }
            }
            return ret;
        }

        private static FieldError Warning(string field, string code, string message, string? name = null, string? value = null)
        {
            FieldError ret = new FieldError { Field = field, Code = code, Message = message };
            if (name != null) ret.Parameters[name] = value ?? "";
            return ret;
        }

        private static List<FieldError> Warnings(PackContent content, bool values, int? index)
        {
            List<FieldError> ret = new List<FieldError>();
            TaskPackManifest pack = content.Loaded.Manifest;
            if (values)
            {
                for (int i = 0; i < pack.Toolchain.Count; i++) Command(pack.Toolchain[i].Probe, PackIssue.PackField + ".toolchain[" + i + "]", ret);
                for (int i = 0; i < pack.Checks.Build.Count; i++) Command(pack.Checks.Build[i], PackIssue.PackField + ".checks.build[" + i + "]", ret);
                for (int i = 0; i < pack.Checks.Test.Count; i++) Command(pack.Checks.Test[i], PackIssue.PackField + ".checks.test[" + i + "]", ret);
            }
            if (index == null || index >= pack.Tasks.Count) return ret;
            PackTask task = pack.Tasks[index.Value];
            for (int i = 0; i < task.Grader.Commands.Count; i++) Command(task.Grader.Commands[i], PackIssue.TaskField + ".grader.commands[" + i + "]", ret);
            if (task.Reference == null) ret.Add(Warning(PackIssue.TaskField + ".reference", PackWarnings.NoReference, "The task has no solution, so nothing proves that it can be solved."));
            if (task.Grader.Type == PackGraderTypeEnum.Rubric) ret.Add(Warning(PackIssue.TaskField + ".grader", PackWarnings.JudgeNeeded, "Only a judge can check this task."));
            return ret;
        }

        private static void Command(PackCommand command, string field, List<FieldError> warnings)
        {
            if (command.Executable.Trim().Contains(' ')) warnings.Add(Warning(field + ".executable", PackWarnings.ProgramSpace, "The program name has a space. Arguments go into fields of their own.", "value", command.Executable));
            // sh -c takes a whole script, so there the signs mean what they look like.
            if (command.Arguments.Contains("-c") || command.Arguments.Contains("-Command") || command.Arguments.Contains("/c")) return;
            for (int i = 0; i < command.Arguments.Count; i++) if (_ShellWords.Contains(command.Arguments[i])) warnings.Add(Warning(field + ".arguments[" + i + "]", PackWarnings.ShellText, "No shell reads this, so the program gets the sign as text.", "value", command.Arguments[i]));
        }

        private async Task<PackReplyResult> GradeAsync(PackTask task, PackContent content, string answer, CancellationToken token)
        {
            TaskResult graded = await _Evaluator.GradeOutputAsync(content.Loaded, task.Id, answer, token).ConfigureAwait(false);
            return new PackReplyResult { Passed = graded.Outcome == TaskOutcomeEnum.Passed, Matched = graded.Matched.ConvertAll(m => m.Id), Missed = graded.Missed, WrongFindings = graded.FalsePositives, Verdict = graded.Verdict, Reason = graded.Reason };
        }

        private PackDetail Detail(Caller caller, PackContent content)
        {
            Pack record = content.Pack;
            string? error = null;
            PackDefinition pack = content.Text == null ? new PackDefinition() : PackJson.Read<PackDefinition>(content.Text.Root, out error);
            string? block = record.BuiltIn ? PackEditBlocks.BuiltIn : content.Text == null || error != null ? PackEditBlocks.Unreadable : null;
            return new PackDetail
            {
                Id = record.Id, Name = record.Name, Description = record.Description, PackHash = record.Hash, Version = content.Text?.Version ?? 0, BuiltIn = record.BuiltIn, Valid = record.Valid, Editable = block == null, EditBlock = block,
                HasComments = content.Text?.HasComments ?? false, Pack = pack, Commands = content.Loaded.Commands(), Approvals = _Hub.Approvals(caller.Scope, RunnerPackFiles.Sha256(content.Loaded)),
                Tasks = Enumerable.Range(0, content.Text?.Tasks.Count ?? 0).Select(i => TaskDetail(content, i)).ToList(), Files = content.Files.Files.Keys.Select(content.Info).ToList(),
                Problems = content.Issues.Where(i => i.Task == null).Select(i => i.Error).Take(_MaxProblems).ToList()
            };
        }

        private static PackTaskDetail TaskDetail(PackContent content, int index)
        {
            bool readable = content.Definitions.TryGetValue(index, out PackTaskDefinition? task);
            string id = content.TaskId(index) ?? "";
            string? block = content.Pack.BuiltIn ? PackEditBlocks.BuiltIn : readable ? null : PackEditBlocks.Unreadable;
            return new PackTaskDetail
            {
                PackId = content.Pack.Id, PackHash = content.Pack.Hash, PackVersion = content.Text!.Version, Id = id, Index = index, Task = task ?? new PackTaskDefinition { Id = id.Length > TestLimits.MaxName ? null : id }, Editable = block == null, EditBlock = block,
                HasComments = content.Text.TaskHasComments(index), Files = task == null ? new List<string>() : content.FilesOf(task), OwnFiles = content.OwnFilesOf(index), Problems = content.Issues.Where(i => i.Task == index).Select(i => i.Error).Take(_MaxProblems).ToList()
            };
        }
    }
}
