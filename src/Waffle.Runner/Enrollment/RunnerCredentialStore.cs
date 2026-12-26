namespace Waffle.Runner.Enrollment
{
    using System;
    using System.IO;
    using System.Text.Json;
    using Waffle.Exceptions;
    using Waffle.Runner.Protocol;
    using Waffle.Runner.Security;

    /// <summary>
    /// Keeps the credential in credential.json, readable by its owner only. Thread safe.
    /// </summary>
    public class RunnerCredentialStore
    {
        /// <summary>
        /// Path of the file.
        /// </summary>
        public string FilePath { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="folder">Runner folder. Not empty.</param>
        /// <exception cref="ArgumentException">Folder is empty.</exception>
        public RunnerCredentialStore(string folder)
        {
            FilePath = Path.Combine(RunnerGuard.Text(folder, 4096, nameof(folder)), "credential.json");
        }

        /// <summary>
        /// Read the credential.
        /// </summary>
        /// <returns>The credential, or null when the runner is not enrolled.</returns>
        /// <exception cref="WaffleConfigurationException">The file is damaged, or other users can read it.</exception>
        public RunnerCredential? Load()
        {
            if (!File.Exists(FilePath)) return null;
            if (!RunnerFiles.IsPrivate(FilePath))
                throw new WaffleConfigurationException("Other users can read " + FilePath + ". Run: chmod 600 \"" + FilePath + "\", and enroll again if somebody may have read it.");
            try
            {
                RunnerCredential? c = JsonSerializer.Deserialize(File.ReadAllText(FilePath), RunnerStorageJsonContext.Default.RunnerCredential);
                if (c == null || c.Secret.Length < 1 || c.RunnerId.Length < 1 || c.Server.Length < 1) throw new WaffleConfigurationException("The file " + FilePath + " is incomplete. Enroll again.");
                return c;
            }
            catch (Exception ex) when (ex is JsonException || ex is ArgumentException)
            {
                // The cause can quote the file, so it is not passed on.
                throw new WaffleConfigurationException("The file " + FilePath + " is damaged. Enroll again.");
            }
        }

        /// <summary>
        /// Write the credential.
        /// </summary>
        /// <param name="credential">Credential. Not null.</param>
        /// <exception cref="ArgumentNullException">Credential is null.</exception>
        public void Save(RunnerCredential credential)
        {
            ArgumentNullException.ThrowIfNull(credential);
            RunnerFiles.EnsureFolder(Path.GetDirectoryName(FilePath)!);
            RunnerFiles.WriteAtomic(FilePath, JsonSerializer.Serialize(credential, RunnerStorageJsonContext.Default.RunnerCredential), true);
        }

        /// <summary>
        /// Make the folder and check that a file can be written there.
        /// </summary>
        /// <exception cref="IOException">It cannot be written.</exception>
        /// <exception cref="UnauthorizedAccessException">It cannot be written.</exception>
        public void Prepare()
        {
            RunnerFiles.EnsureFolder(Path.GetDirectoryName(FilePath)!);
            RunnerFiles.WriteAtomic(FilePath + ".check", "", false);
            File.Delete(FilePath + ".check");
        }

        /// <summary>
        /// Delete a credential that the server revoked. Another one, which was stored meanwhile, stays.
        /// </summary>
        /// <param name="credential">The revoked credential. Not null.</param>
        /// <exception cref="ArgumentNullException">Credential is null.</exception>
        public void Remove(RunnerCredential credential)
        {
            ArgumentNullException.ThrowIfNull(credential);
            RunnerCredential? stored;
            try
            {
                stored = Load();
            }
            catch (WaffleConfigurationException)
            {
                return;
            }
            if (stored != null && String.Equals(stored.Secret, credential.Secret, StringComparison.Ordinal)) File.Delete(FilePath);
        }
    }
}
