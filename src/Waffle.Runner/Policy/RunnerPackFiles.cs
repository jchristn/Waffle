namespace Waffle.Runner.Policy
{
    using System;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Packs;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// Reads task packs for the runner and identifies them by the content hash of the pack loader, so that the runner, the
    /// server and the waffle pack command name the same content the same way. Thread safe (stateless).
    /// </summary>
    public static class RunnerPackFiles
    {
        private const string _Prefix = "sha256:";

        /// <summary>
        /// The content hash as the protocol and the policy write it.
        /// </summary>
        /// <param name="pack">Pack. Not null.</param>
        /// <returns>64 lowercase hexadecimal digits.</returns>
        /// <exception cref="ArgumentNullException">Pack is null.</exception>
        public static string Sha256(TaskPack pack)
        {
            ArgumentNullException.ThrowIfNull(pack);
            return RunnerGuard.Sha256(pack.ContentHash.StartsWith(_Prefix, StringComparison.Ordinal) ? pack.ContentHash.Substring(_Prefix.Length) : pack.ContentHash, nameof(pack));
        }

        /// <summary>
        /// Read an approved pack into memory. What is returned is what was approved, whatever happens to the folder later.
        /// </summary>
        /// <param name="rule">Rule. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The pack.</returns>
        /// <exception cref="ArgumentNullException">Rule is null.</exception>
        /// <exception cref="WaffleConfigurationException">The folder cannot be read, or its content is not the approved one.</exception>
        public static async Task<TaskPack> LoadApprovedAsync(RunnerPackRule rule, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(rule);
            TaskPack pack;
            try
            {
                pack = await TaskPackLoader.LoadAsync(rule.Path, token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is WaffleException || ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                throw new WaffleConfigurationException("The approved pack '" + rule.Name + "' cannot be read.", ex);
            }
            // A pack that the loader could not read whole has a hash of what it did read, so validity counts as well.
            if (!pack.IsValid || !String.Equals(Sha256(pack), rule.Sha256, StringComparison.Ordinal))
                throw new WaffleConfigurationException("The approved pack '" + rule.Name + "' changed since it was approved.");
            return pack;
        }
    }
}
