namespace Test.Shared.Packs
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Workspaces;

    /// <summary>
    /// A workspace on another computer that can also hash files there.
    /// </summary>
    public sealed class HashingWorkspace : CoreWorkspace, IWorkspaceHashes
    {
        /// <summary>
        /// Called instead of hashing, or null.
        /// </summary>
        public Func<string?>? Instead { get; set; }

        /// <summary>
        /// True to hash as git does, with the git on this computer.
        /// </summary>
        public bool Git { get; set; }

        /// <inheritdoc />
        public WorkspaceHashEnum HashKind
        {
            get { return Git ? WorkspaceHashEnum.GitBlobSha1 : WorkspaceHashEnum.Sha256; }
        }

        /// <inheritdoc />
        public async Task<string?> HashAsync(string relativePath, CancellationToken token)
        {
            if (Instead != null) return Instead();
            if (!Git) return await ((IWorkspaceHashes)Inner).HashAsync(relativePath, token).ConfigureAwait(false);
            WorkspaceCommand command = new WorkspaceCommand("git", new[] { "hash-object", "--no-filters", "--", relativePath });
            WorkspaceCommandResult r = await Inner.RunAsync(command, token).ConfigureAwait(false);
            return r.ExitCode == 0 ? r.StandardOutput.ToUpperInvariant() : null;
        }
    }
}
