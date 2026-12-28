namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Encodings.Web;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Workspaces;

    /// <summary>
    /// Converts packs of another tool with the same layout: a manifest with a fixture, a toolchain and tasks. It copies the
    /// files unchanged, writes waffle-pack.json and lists every field it did not carry over. Thread safe (stateless).
    /// </summary>
    public static class TaskPackConverter
    {
        /// <summary>
        /// Convert a pack.
        /// </summary>
        /// <param name="source">Folder with one manifest whose name ends in pack.json. Not blank and not changed.</param>
        /// <param name="target">Folder for the new pack. Must be missing or empty.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>What was left out and what is still wrong.</returns>
        /// <exception cref="ArgumentException">A folder is null or blank.</exception>
        /// <exception cref="WaffleConfigurationException">The source cannot be read as a pack, or the target has files.</exception>
        /// <exception cref="OperationCanceledException">Canceled. The target may then be partly written.</exception>
        public static Task<PackConversionResult> ConvertAsync(string source, string target, CancellationToken token)
        {
            return ConvertAsync(source, target, new PackConversionOptions(), token);
        }

        /// <summary>
        /// Convert a pack and add what its manifest does not say.
        /// </summary>
        /// <param name="source">Folder with one manifest whose name ends in pack.json. Not blank and not changed.</param>
        /// <param name="target">Folder for the new pack. Must be missing or empty.</param>
        /// <param name="options">What to add. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>What was left out and what is still wrong.</returns>
        /// <exception cref="ArgumentException">A folder is null or blank, or options is null.</exception>
        /// <exception cref="WaffleConfigurationException">The source cannot be read as a pack, or the target has files.</exception>
        /// <exception cref="OperationCanceledException">Canceled. The target may then be partly written.</exception>
        public static async Task<PackConversionResult> ConvertAsync(string source, string target, PackConversionOptions options, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(options);
            Guard.NotBlank(source, nameof(source));
            Guard.NotBlank(target, nameof(target));
            string from = Path.GetFullPath(source);
            string to = Path.GetFullPath(target);
            if (!Directory.Exists(from)) throw new WaffleConfigurationException("Pack folder '" + from + "' does not exist.");
            if (File.Exists(to) || (Directory.Exists(to) && Directory.EnumerateFileSystemEntries(to).Any())) throw new WaffleConfigurationException("Target '" + to + "' is not an empty folder.");
            if ((to + Path.DirectorySeparatorChar).StartsWith(from + Path.DirectorySeparatorChar, StringComparison.Ordinal)) throw new WaffleConfigurationException("The target must not be inside the source.");

            List<PackProblem> problems = new List<PackProblem>();
            Dictionary<string, byte[]> files = await PackFileReader.ReadAsync(from, problems, token).ConfigureAwait(false);
            PackFileReader.CheckNames(files.Keys, problems);
            if (problems.Count > 0) throw new WaffleConfigurationException("Pack '" + from + "' cannot be converted: " + String.Join("; ", problems.Take(5)) + ".");
            List<string> manifests = files.Keys.Where(f => !f.Contains('/') && f.EndsWith("pack.json", StringComparison.OrdinalIgnoreCase)).ToList();
            if (manifests.Count != 1) throw new WaffleConfigurationException("Folder '" + from + "' has " + manifests.Count + " files whose name ends in pack.json; one is needed.");
            if (manifests[0] == TaskPack.ManifestFileName) throw new WaffleConfigurationException("Folder '" + from + "' is a Waffle pack already.");

            PackConversionResult ret = new PackConversionResult { Directory = to };
            byte[] manifest = Manifest(files[manifests[0]], options, ret.Unmapped);
            files.Remove(manifests[0]);
            files[TaskPack.ManifestFileName] = manifest;
            Directory.CreateDirectory(to);
            LocalWorkspace workspace = new LocalWorkspace(to);
            await using (workspace.ConfigureAwait(false))
            {
                foreach (string file in files.Keys.OrderBy(f => f, StringComparer.Ordinal)) await workspace.WriteAsync(file, files[file], token).ConfigureAwait(false);
            }
            TaskPack pack = await TaskPackLoader.LoadAsync(to, token).ConfigureAwait(false);
            ret.Problems = pack.Problems.ToList();
            for (int i = 0; i < pack.Manifest.Tasks.Count; i++)
                if (pack.Manifest.Tasks[i].Reference == null) ret.Problems.Add(PackProblem.Of("$.tasks[" + i + "].reference", PackProblemCodes.NotProven, pack.Manifest.Tasks[i].Id + " needs a reference solution, which the original has no field for"));
            return ret;
        }

        private static byte[] Manifest(byte[] json, PackConversionOptions options, List<PackUnmappedField> unmapped)
        {
            ReadOnlyMemory<byte> text = PackText.HasMark(json) ? json.AsMemory(3) : json;
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(text, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip, MaxDepth = 32 }))
                using (MemoryStream memory = new MemoryStream())
                {
                    using (Utf8JsonWriter w = new Utf8JsonWriter(memory, new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
                    {
                        Root(doc.RootElement, w, options, unmapped);
                    }
                    memory.WriteByte((byte)'\n');
                    // The writer uses the line endings of the computer, but the hash of a pack must be the same everywhere.
                    return Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(memory.ToArray()).Replace("\r\n", "\n", StringComparison.Ordinal));
                }
            }
            catch (JsonException ex)
            {
                throw new WaffleConfigurationException("The manifest is not valid JSON: " + ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                throw new WaffleConfigurationException("The manifest does not have the expected shape: " + ex.Message);
            }
        }

        private static void Root(JsonElement root, Utf8JsonWriter w, PackConversionOptions options, List<PackUnmappedField> unmapped)
        {
            w.WriteStartObject();
            w.WriteString("schemaVersion", "1.0");
            foreach (JsonProperty p in root.EnumerateObject())
            {
                string path = "$." + p.Name;
                switch (p.Name.ToLowerInvariant())
                {
                    case "schemaversion":
                    case "verdicts":
                        break;
                    case "id":
                    case "name":
                    case "version":
                    case "domain":
                    case "description":
                        Copy(w, p.Name.ToLowerInvariant(), p.Value);
                        break;
                    case "fixture":
                        w.WriteStartObject("fixture");
                        foreach (JsonProperty f in p.Value.EnumerateObject())
                        {
                            if (String.Equals(f.Name, "path", StringComparison.OrdinalIgnoreCase)) Copy(w, "path", f.Value);
                            else if (String.Equals(f.Name, "defaultBranch", StringComparison.OrdinalIgnoreCase)) Left(unmapped, path + "." + f.Name, f.Value, "not needed: a workspace is a folder of files, not a repository with branches", true);
                            else Left(unmapped, path + "." + f.Name, f.Value, "Waffle has no such field");
                        }
                        w.WriteEndObject();
                        break;
                    case "toolchain":
                        Objects(w, "toolchain", p.Value, path, unmapped, "name", "executable", "arguments", "hint");
                        break;
                    case "stagechecks":
                        Checks(w, p.Value, path, unmapped);
                        break;
                    case "tasks":
                        Verdicts(w, options.Verdicts, Member(root, "verdicts"), p.Value);
                        w.WriteStartArray("tasks");
                        int i = 0;
                        foreach (JsonElement task in p.Value.EnumerateArray()) Task(w, task, path + "[" + i++ + "]", options, unmapped);
                        w.WriteEndArray();
                        break;
                    default:
                        Left(unmapped, path, p.Value, "Waffle has no such field");
                        break;
                }
            }
            w.WriteEndObject();
        }

        private static void Checks(Utf8JsonWriter w, JsonElement el, string path, List<PackUnmappedField> unmapped)
        {
            w.WriteStartObject("checks");
            foreach (JsonProperty p in el.EnumerateObject())
            {
                string name = p.Name.ToLowerInvariant() == "buildcommand" ? "build" : p.Name.ToLowerInvariant() == "testcommand" ? "test" : "";
                List<string[]>? commands = name.Length > 0 && p.Value.ValueKind == JsonValueKind.String ? Commands(p.Value.GetString()!) : null;
                if (commands == null)
                {
                    if (p.Value.ValueKind != JsonValueKind.Null) Left(unmapped, path + "." + p.Name, p.Value, name.Length > 0 ? "needs a shell; write it as an executable and arguments under checks." + name : "Waffle has no such field");
                    continue;
                }
                w.WriteStartArray(name);
                foreach (string[] c in commands)
                {
                    w.WriteStartObject();
                    w.WriteString("executable", c[0]);
                    w.WriteStartArray("arguments");
                    foreach (string a in c.Skip(1)) w.WriteStringValue(a);
                    w.WriteEndArray();
                    w.WriteEndObject();
                }
                w.WriteEndArray();
            }
            w.WriteEndObject();
        }

        /// <summary>
        /// Split a command line that means the same without a shell. Null when it might not.
        /// </summary>
        private static List<string[]>? Commands(string line)
        {
            List<string[]> ret = new List<string[]>();
            foreach (string part in line.Split("&&"))
            {
                if (part.IndexOfAny("'\"\\$`|&;<>(){}[]*?~#%!\n\r".ToCharArray()) >= 0) return null;
                string[] words = part.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (words.Length < 1 || words[0].Contains('=')) return null;
                ret.Add(words);
            }
            return ret;
        }

        /// <summary>
        /// Every word that the caller, the manifest or a task names, once each and without regard to case.
        /// </summary>
        private static void Verdicts(Utf8JsonWriter w, List<string> known, JsonElement? declared, JsonElement tasks)
        {
            SortedDictionary<string, string> words = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (string v in known) words.TryAdd(PackVerdict.Normalize(v), v.Trim());
            Words(declared, words);
            foreach (JsonElement task in tasks.EnumerateArray())
            {
                JsonElement? grader = Member(task, "grader");
                Words(grader == null ? null : Member(grader.Value, "expectedVerdicts"), words);
            }
            if (words.Count < 1) return;
            w.WriteStartArray("verdicts");
            foreach (string v in words.Values) w.WriteStringValue(v);
            w.WriteEndArray();
        }

        private static void Words(JsonElement? list, SortedDictionary<string, string> words)
        {
            if (list == null || list.Value.ValueKind != JsonValueKind.Array) return;
            foreach (JsonElement v in list.Value.EnumerateArray()) if (v.ValueKind == JsonValueKind.String) words.TryAdd(PackVerdict.Normalize(v.GetString()!), v.GetString()!);
        }

        private static void Task(Utf8JsonWriter w, JsonElement task, string path, PackConversionOptions options, List<PackUnmappedField> unmapped)
        {
            w.WriteStartObject();
            bool role = false;
            foreach (JsonProperty p in task.EnumerateObject())
            {
                string at = path + "." + p.Name;
                switch (p.Name.ToLowerInvariant())
                {
                    case "id":
                    case "title":
                    case "difficulty":
                    case "prompt":
                    case "attachments":
                    case "setup":
                    case "toolchain":
                        Copy(w, p.Name.ToLowerInvariant(), p.Value);
                        break;
                    case "role":
                    case "persona":
                    case "employee":
                        if (role || p.Value.ValueKind != JsonValueKind.String)
                        {
                            Left(unmapped, at, p.Value, "labels.role is set already, or this is not text");
                            break;
                        }
                        role = true;
                        w.WriteStartObject("labels");
                        w.WriteString("role", p.Value.GetString());
                        w.WriteEndObject();
                        break;
                    case "timeoutminutes":
                        int minutes;
                        if (p.Value.ValueKind == JsonValueKind.Number && p.Value.TryGetInt32(out minutes) && minutes >= 1 && minutes <= 1440) w.WriteNumber("timeoutSeconds", minutes * 60);
                        else if (p.Value.ValueKind != JsonValueKind.Null) Left(unmapped, at, p.Value, "must be 1 to 1440 minutes");
                        break;
                    case "grader":
                        Grader(w, p.Value, at, options, unmapped);
                        break;
                    default:
                        Left(unmapped, at, p.Value, "Waffle has no such field; use labels to keep it");
                        break;
                }
            }
            w.WriteEndObject();
        }

        private static void Grader(Utf8JsonWriter w, JsonElement grader, string path, PackConversionOptions options, List<PackUnmappedField> unmapped)
        {
            w.WriteStartObject("grader");
            string type = Member(grader, "type")?.ToString().ToLowerInvariant() ?? "";
            bool runs = type == "command" || type == "mutation";
            foreach (JsonProperty p in grader.EnumerateObject())
            {
                string at = path + "." + p.Name;
                string name = p.Name.ToLowerInvariant();
                if (name == "type")
                {
                    string? known = Enum.GetNames<PackGraderTypeEnum>().FirstOrDefault(n => n.ToLowerInvariant() == type);
                    if (known != null) w.WriteString("type", Char.ToLowerInvariant(known[0]) + known.Substring(1));
                    else Left(unmapped, at, p.Value, "Waffle has no such grader");
                }
                else if (runs && name == "overlay") Copy(w, "overlay", p.Value);
                else if (runs && name == "commands") Objects(w, "commands", p.Value, at, unmapped, "executable", "arguments", "expectedExitCode", "timeoutSeconds");
                else if (type == "mutation" && name == "mutants") Objects(w, "mutants", p.Value, at, unmapped, "id", "file", "find", "replace");
                else if (type == "bytecomparison" && name == "files") Objects(w, "files", p.Value, at, unmapped, "path", "expected");
                else if (type == "seededset" && name == "seeded") Objects(w, "seeded", p.Value, at, unmapped, "id", "description", "keywords");
                else if (type == "seededset" && name == "blockingsections") Copy(w, "findingSections", p.Value);
                else if (type == "seededset" && name == "expectedverdicts") Copy(w, "expectedVerdicts", p.Value);
                else if (type == "seededset" && name == "matchanywhere") Copy(w, "matchAnywhere", p.Value);
                else if (type == "seededset" && name == "minmatched") Copy(w, "minMatched", p.Value);
                else if (type == "seededset" && name == "maxfalsepositives") Copy(w, "maxFalsePositives", p.Value);
                else if (type == "rubric" && name == "rubric") Copy(w, "rubric", p.Value);
                else if (type == "rubric" && name == "schema") Copy(w, "outputSchemaName", p.Value);
                else Left(unmapped, at, p.Value, "the " + type + " grader has no such field");
            }
            if (type == "seededset" && options.VerdictReader != null) w.WriteString("verdictReader", options.VerdictReader);
            w.WriteEndObject();
        }

        private static void Objects(Utf8JsonWriter w, string name, JsonElement list, string path, List<PackUnmappedField> unmapped, params string[] fields)
        {
            if (list.ValueKind == JsonValueKind.Null) return;
            w.WriteStartArray(name);
            int i = 0;
            foreach (JsonElement item in list.EnumerateArray())
            {
                w.WriteStartObject();
                Fields(w, item, path + "[" + i++ + "]", unmapped, fields);
                w.WriteEndObject();
            }
            w.WriteEndArray();
        }

        private static void Fields(Utf8JsonWriter w, JsonElement item, string path, List<PackUnmappedField> unmapped, params string[] fields)
        {
            foreach (JsonProperty p in item.EnumerateObject())
            {
                string? field = fields.FirstOrDefault(f => String.Equals(f, p.Name, StringComparison.OrdinalIgnoreCase));
                if (field != null) Copy(w, field, p.Value);
                else Left(unmapped, path + "." + p.Name, p.Value, "Waffle has no such field");
            }
        }

        private static void Copy(Utf8JsonWriter w, string name, JsonElement value)
        {
            if (value.ValueKind == JsonValueKind.Null) return;
            w.WritePropertyName(name);
            value.WriteTo(w);
        }

        private static JsonElement? Member(JsonElement el, string name)
        {
            foreach (JsonProperty p in el.EnumerateObject()) if (String.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) return p.Value;
            return null;
        }

        private static void Left(List<PackUnmappedField> unmapped, string path, JsonElement value, string note, bool ignored = false)
        {
            if (value.ValueKind == JsonValueKind.Null) return;
            unmapped.Add(new PackUnmappedField { Path = path, Value = PackOutput.Head(value.GetRawText(), 200), Note = note, Ignored = ignored });
        }
    }
}
