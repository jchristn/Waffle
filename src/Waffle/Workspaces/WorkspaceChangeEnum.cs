namespace Waffle.Workspaces
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// How a file differs between two snapshots.
    /// </summary>
    [JsonConverter(typeof(WorkspaceChangeConverter))]
    public enum WorkspaceChangeEnum
    {
        /// <summary>
        /// Only in the later snapshot.
        /// </summary>
        Added,

        /// <summary>
        /// In both, with different content.
        /// </summary>
        Modified,

        /// <summary>
        /// Only in the earlier snapshot.
        /// </summary>
        Deleted
    }
}
