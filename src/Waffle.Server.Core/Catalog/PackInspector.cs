namespace Waffle.Server.Core.Catalog
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json;
    using Waffle.Packs;
    using Waffle.Runner.Policy;
    using Waffle.Server.Core.Errors;

    /// <summary>
    /// Checks the structure of a pack without running anything in it. A runner proves that its tasks work.
    /// </summary>
    public static class PackInspector
    {
        /// <summary>
        /// Name of the pack document.
        /// </summary>
        public const string DocumentName = "waffle-pack.json";

        /// <summary>
        /// Check a pack.
        /// </summary>
        /// <param name="files">Files.</param>
        /// <returns>What was found.</returns>
        /// <exception cref="ServerException"><c>uploadInvalid</c>: the pack document is not text.</exception>
        public static SuiteInspection Inspect(FileSet files)
        {
            Require.NotNull(files, nameof(files));
            SuiteInspection ret = new SuiteInspection();
            if (!files.Files.ContainsKey(DocumentName))
            {
                ret.Errors.Add("There is no " + DocumentName + " at the top.");
                return ret;
            }
            try
            {
                using JsonDocument document = JsonDocument.Parse(files.Text(DocumentName), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
                JsonElement root = document.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                {
                    ret.Errors.Add(DocumentName + " must be a JSON object.");
                    return ret;
                }
                ret.Name = Text(root, "name") ?? Text(root, "id");
                ret.Version = Text(root, "version");
                ret.Language = Text(root, "language") ?? Text(root, "toolchain");
                if (ret.Name == null) ret.Errors.Add("The pack has no `name` or `id`.");
                if (!root.TryGetProperty("tasks", out JsonElement tasks) || tasks.ValueKind != JsonValueKind.Array)
                {
                    ret.Errors.Add("The pack has no `tasks` list.");
                    return ret;
                }
                HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
                foreach (JsonElement task in tasks.EnumerateArray())
                {
                    ret.ItemCount++;
                    string? id = task.ValueKind == JsonValueKind.Object ? Text(task, "id") : null;
                    if (id == null) ret.Errors.Add("Task " + ret.ItemCount + " has no `id`.");
                    else if (!ids.Add(id)) ret.Errors.Add("The task id " + id + " appears twice.");
                }
                if (ret.ItemCount < 1) ret.Errors.Add("The pack has no tasks.");
                // The same as `waffle pack show` prints and as runners compare with their policy.
                if (ret.Errors.Count < 1) ret.Hash = RunnerPackFiles.Sha256(TaskPackLoader.FromFiles(files.Files));
            }
            catch (JsonException e)
            {
                ret.Errors.Add(DocumentName + " is not valid JSON: " + e.Message);
            }
            return ret;
        }

        private static string? Text(JsonElement element, string name)
        {
            if (!element.TryGetProperty(name, out JsonElement value)) return null;
            string? ret = value.ValueKind == JsonValueKind.String ? value.GetString() : value.ValueKind == JsonValueKind.Number ? value.GetRawText() : null;
            return String.IsNullOrWhiteSpace(ret) ? null : ret.Length > 256 ? ret.Substring(0, 256) : ret;
        }
    }
}
