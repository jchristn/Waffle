namespace Waffle.Runner.Agent
{
    using System;
    using System.IO;
    using System.Text.Json;
    using Waffle.Runner.Protocol;
    using Waffle.Runner.Security;

    /// <summary>
    /// Reads and writes status.json, and tells whether a runner process uses the folder. Thread safe.
    /// </summary>
    public class RunnerStatusStore
    {
        private readonly string _Folder;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="folder">Runner folder. Not empty.</param>
        /// <exception cref="ArgumentException">Folder is empty.</exception>
        public RunnerStatusStore(string folder)
        {
            _Folder = RunnerGuard.Text(folder, 4096, nameof(folder));
        }

        /// <summary>
        /// Read the last status.
        /// </summary>
        /// <returns>Status, or null when there is none that can be read.</returns>
        public RunnerStatus? Load()
        {
            string file = Path.Combine(_Folder, "status.json");
            try
            {
                return File.Exists(file) ? JsonSerializer.Deserialize(File.ReadAllText(file), RunnerStorageJsonContext.Default.RunnerStatus) : null;
            }
            catch (Exception ex) when (ex is JsonException || ex is ArgumentException || ex is IOException)
            {
                return null;
            }
        }

        /// <summary>
        /// Write the status.
        /// </summary>
        /// <param name="status">Status. Not null.</param>
        /// <exception cref="ArgumentNullException">Status is null.</exception>
        public void Save(RunnerStatus status)
        {
            ArgumentNullException.ThrowIfNull(status);
            RunnerFiles.WriteAtomic(Path.Combine(_Folder, "status.json"), JsonSerializer.Serialize(status, RunnerStorageJsonContext.Default.RunnerStatus), false);
        }

        /// <summary>
        /// Status as JSON.
        /// </summary>
        /// <param name="status">Status. Not null.</param>
        /// <returns>Indented JSON.</returns>
        /// <exception cref="ArgumentNullException">Status is null.</exception>
        public static string ToJson(RunnerStatus status)
        {
            ArgumentNullException.ThrowIfNull(status);
            return JsonSerializer.Serialize(status, RunnerStorageJsonContext.Default.RunnerStatus);
        }

        /// <summary>
        /// Whether a runner process uses the folder now.
        /// </summary>
        /// <returns>True when one does.</returns>
        public bool IsRunning()
        {
            string file = Path.Combine(_Folder, "runner.lock");
            if (!File.Exists(file)) return false;
            FileStream? taken = TryLock(_Folder);
            taken?.Dispose();
            return taken == null;
        }

        internal static FileStream? TryLock(string folder)
        {
            try
            {
                return new FileStream(Path.Combine(folder, "runner.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return null;
            }
        }
    }
}
