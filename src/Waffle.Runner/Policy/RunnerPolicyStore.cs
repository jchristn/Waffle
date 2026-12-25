namespace Waffle.Runner.Policy
{
    using System;
    using System.IO;
    using System.Text.Json;
    using Waffle.Exceptions;
    using Waffle.Runner.Protocol;
    using Waffle.Runner.Security;

    /// <summary>
    /// Reads and writes runner.json. A missing file gives the default policy; a damaged one is an error and never falls
    /// back to the default. Thread safe.
    /// </summary>
    public class RunnerPolicyStore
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
        public RunnerPolicyStore(string folder)
        {
            FilePath = Path.Combine(RunnerGuard.Text(folder, 4096, nameof(folder)), "runner.json");
        }

        /// <summary>
        /// Read the policy.
        /// </summary>
        /// <returns>The policy.</returns>
        /// <exception cref="WaffleConfigurationException">The file is damaged, has an unknown property or a value out of range.</exception>
        public RunnerPolicy Load()
        {
            if (!File.Exists(FilePath)) return new RunnerPolicy();
            try
            {
                return JsonSerializer.Deserialize(File.ReadAllText(FilePath), RunnerStorageJsonContext.Default.RunnerPolicy)
                    ?? throw new WaffleConfigurationException("The file " + FilePath + " is empty.");
            }
            catch (Exception ex) when (ex is JsonException || ex is ArgumentException || ex is IOException || ex is UnauthorizedAccessException)
            {
                throw new WaffleConfigurationException("The file " + FilePath + " cannot be used: " + ex.Message, ex);
            }
        }

        /// <summary>
        /// Write the policy.
        /// </summary>
        /// <param name="policy">Policy. Not null.</param>
        /// <exception cref="ArgumentNullException">Policy is null.</exception>
        public void Save(RunnerPolicy policy)
        {
            ArgumentNullException.ThrowIfNull(policy);
            RunnerFiles.EnsureFolder(Path.GetDirectoryName(FilePath)!);
            RunnerFiles.WriteAtomic(FilePath, JsonSerializer.Serialize(policy, RunnerStorageJsonContext.Default.RunnerPolicy), true);
        }
    }
}
