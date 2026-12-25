namespace Waffle.Workspaces
{
    /// <summary>
    /// How a workspace hashes a file.
    /// </summary>
    public enum WorkspaceHashEnum
    {
        /// <summary>
        /// SHA-256 of the bytes, as sha256sum prints it.
        /// </summary>
        Sha256,

        /// <summary>
        /// The object id of a git blob, as "git hash-object --no-filters" prints it in a repository with SHA-1 ids.
        /// </summary>
        GitBlobSha1
    }
}
