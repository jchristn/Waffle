namespace Test.Shared.Packs
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using Waffle.Packs;
    using Waffle.Workspaces;

    /// <summary>
    /// Builds small packs in memory. JSON is written with single quotes.
    /// </summary>
    public sealed class PackBuilder
    {
        /// <summary>
        /// Files by pack path, without the manifest.
        /// </summary>
        public Dictionary<string, byte[]> Files { get; } = new Dictionary<string, byte[]>(StringComparer.Ordinal);

        /// <summary>
        /// Tasks as JSON with single quotes.
        /// </summary>
        public List<string> Tasks { get; } = new List<string>();

        /// <summary>
        /// Further top-level fields as JSON with single quotes, each followed by a comma.
        /// </summary>
        public string Extra { get; set; } = "";

        /// <summary>
        /// Pack id.
        /// </summary>
        public string Id { get; set; } = "small";

        /// <summary>
        /// Whether commands can run in these tests: they are written for sh.
        /// </summary>
        public static bool HasShell { get; } = !OperatingSystem.IsWindows();

        /// <summary>
        /// Reason to skip a case that runs commands, or null.
        /// </summary>
        public static string? NeedsShell
        {
            get { return HasShell ? null : "runs sh commands"; }
        }

        /// <summary>
        /// A pack whose fixture is one file, value.txt, with the text old.
        /// </summary>
        public PackBuilder()
        {
            Add("fixture/value.txt", "old\n");
        }

        /// <summary>
        /// Add a text file.
        /// </summary>
        /// <param name="path">Path in the pack.</param>
        /// <param name="text">Text.</param>
        /// <returns>This.</returns>
        public PackBuilder Add(string path, string text)
        {
            Files[path] = Encoding.UTF8.GetBytes(text);
            return this;
        }

        /// <summary>
        /// Add a task.
        /// </summary>
        /// <param name="id">Id.</param>
        /// <param name="grader">Grader as JSON with single quotes.</param>
        /// <param name="more">Further fields, starting with a comma.</param>
        /// <returns>This.</returns>
        public PackBuilder Task(string id, string grader, string more = "")
        {
            Tasks.Add("{'id':'" + id + "','title':'Title of " + id + "','prompt':'Do " + id + ".','grader':" + grader + more + "}");
            return this;
        }

        /// <summary>
        /// A command in JSON with single quotes that runs a script with sh. The script may not contain single quotes.
        /// </summary>
        /// <param name="script">Script. Double quotes are escaped here.</param>
        /// <param name="more">Further fields, starting with a comma.</param>
        /// <returns>JSON.</returns>
        public static string Sh(string script, string more = "")
        {
            return "{'executable':'sh','arguments':['-c','" + script.Replace("\\", "\\\\").Replace("\"", "\\\"") + "']" + more + "}";
        }

        /// <summary>
        /// The manifest.
        /// </summary>
        /// <returns>JSON.</returns>
        public string Manifest()
        {
            return Json("{'schemaVersion':'1.0','id':'" + Id + "','name':'Small','version':3," + Extra + "'fixture':{'path':'fixture'},'tasks':[" + String.Join(",", Tasks) + "]}");
        }

        /// <summary>
        /// Write the pack to a new or existing folder.
        /// </summary>
        /// <param name="folder">Folder. Not null.</param>
        /// <returns>The content hash as the runner writes it.</returns>
        public string Save(string folder)
        {
            ArgumentNullException.ThrowIfNull(folder);
            foreach (KeyValuePair<string, byte[]> file in Files)
            {
                string path = Path.Combine(folder, file.Key);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllBytes(path, file.Value);
            }
            File.WriteAllText(Path.Combine(folder, TaskPack.ManifestFileName), Manifest());
            return Valid().ContentHash.Substring("sha256:".Length);
        }

        /// <summary>
        /// Load the pack without checking it.
        /// </summary>
        /// <returns>Pack, perhaps with problems.</returns>
        public TaskPack Load()
        {
            Dictionary<string, byte[]> all = new Dictionary<string, byte[]>(Files, StringComparer.Ordinal);
            all[TaskPack.ManifestFileName] = Encoding.UTF8.GetBytes(Manifest());
            return TaskPackLoader.FromFiles(all);
        }

        /// <summary>
        /// Load the pack and fail when it has problems.
        /// </summary>
        /// <returns>Pack.</returns>
        public TaskPack Valid()
        {
            TaskPack pack = Load();
            if (!pack.IsValid) throw new InvalidOperationException("The test pack is invalid: " + String.Join("; ", pack.Problems.Select(p => p.ToString())));
            return pack;
        }

        /// <summary>
        /// Turn single quotes into double quotes.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>JSON.</returns>
        public static string Json(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            // Escaped double quotes inside a script stay escaped.
            return text.Replace('\'', '"');
        }
    }
}
