namespace Waffle.Runner.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Text;
    using System.Text.Json;
    using Waffle.Exceptions;
    using Waffle.Hashing;
    using Waffle.Packs;
    using Waffle.Runner.Protocol;
    using Waffle.Runner.Security;

    /// <summary>
    /// Keeps finished trials of task packs, one per line with a checksum, so that a restarted runner does not repeat them.
    /// The first line names the packs and settings the trials belong to. Thread safe.
    /// </summary>
    internal sealed class RunnerPackJournal
    {
        private static readonly PackJsonContext _Json = new PackJsonContext(new JsonSerializerOptions(PackJsonContext.Default.Options) { WriteIndented = false });
        private readonly object _Lock = new object();
        private readonly string _Path;
        private readonly string _Identity;
        private readonly RunnerSecrets _Secrets;

        internal RunnerPackJournal(string path, string identity, RunnerSecrets secrets)
        {
            _Path = RunnerGuard.Text(path, 4096, nameof(path));
            _Identity = Fnv1a.Hex64(RunnerGuard.NotNull(identity, nameof(identity)));
            _Secrets = RunnerGuard.NotNull(secrets, nameof(secrets));
        }

        internal static string Text(TaskResult result)
        {
            ArgumentNullException.ThrowIfNull(result);
            return JsonSerializer.Serialize(result, _Json.TaskResult);
        }

        internal static string Text(PackEvaluation result)
        {
            ArgumentNullException.ThrowIfNull(result);
            return JsonSerializer.Serialize(result, _Json.PackEvaluation);
        }

        /// <summary>
        /// Read the finished trials. A last line that was cut off is left out and removed from the file.
        /// </summary>
        /// <returns>Trials; none when there is no file.</returns>
        /// <exception cref="WaffleConfigurationException">A line is damaged, or the journal belongs to other packs or settings.</exception>
        internal List<TaskResult> Read()
        {
            List<TaskResult> ret = new List<TaskResult>();
            lock (_Lock)
            {
                if (!File.Exists(_Path)) return ret;
                byte[] bytes = File.ReadAllBytes(_Path);
                int whole = Array.LastIndexOf(bytes, (byte)'\n') + 1;
                string[] lines = Encoding.UTF8.GetString(bytes, 0, whole).Split('\n');
                for (int i = 0; i < lines.Length - 1; i++)
                {
                    string line = lines[i];
                    string json = line.Length > 17 ? line.Substring(17) : "";
                    if (line.Length < 18 || !String.Equals(line.Substring(0, 17), Fnv1a.Hex64(json) + " ", StringComparison.Ordinal)) throw Damaged(i + 1);
                    if (i == 0)
                    {
                        if (!String.Equals(json, _Identity, StringComparison.Ordinal)) throw new WaffleConfigurationException("The journal of the task packs belongs to other packs or settings.");
                        continue;
                    }
                    try
                    {
                        ret.Add(JsonSerializer.Deserialize(json, _Json.TaskResult) ?? throw Damaged(i + 1));
                    }
                    catch (Exception ex) when (ex is JsonException || ex is ArgumentException)
                    {
                        throw Damaged(i + 1);
                    }
                }
                if (whole < bytes.Length) using (FileStream stream = RunnerFiles.Create(_Path, FileMode.Open)) stream.SetLength(whole);
            }
            return ret;
        }

        /// <summary>
        /// Add a finished trial.
        /// </summary>
        /// <param name="result">Trial. Not null.</param>
        /// <exception cref="IOException">It could not be written.</exception>
        internal void Append(TaskResult result)
        {
            string json = _Secrets.ScrubJson(Text(result));
            lock (_Lock)
            {
                using (FileStream stream = RunnerFiles.Create(_Path, FileMode.Append))
                {
                    long before = stream.Length;
                    byte[] bytes = new UTF8Encoding(false).GetBytes((before < 1 ? Line(_Identity) : "") + Line(json));
                    try
                    {
                        stream.Write(bytes, 0, bytes.Length);
                        stream.Flush();
                    }
                    catch (IOException)
                    {
                        stream.SetLength(before);
                        throw;
                    }
                }
            }
        }

        private static string Line(string text)
        {
            return Fnv1a.Hex64(text) + " " + text + "\n";
        }

        private static WaffleConfigurationException Damaged(int line)
        {
            return new WaffleConfigurationException("Line " + line.ToString(CultureInfo.InvariantCulture) + " of the journal of the task packs is damaged.");
        }
    }
}
