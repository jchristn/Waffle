namespace Waffle.Packs
{
    /// <summary>
    /// A known good answer, used only to validate the task. The subject never sees it.
    /// </summary>
    public class PackReference
    {
        /// <summary>
        /// Folder in the pack copied over the prepared workspace, or null.
        /// </summary>
        public string? Overlay { get; set; }

        /// <summary>
        /// File in the pack with the final message of a good answer, or null.
        /// </summary>
        public string? Output { get; set; }
    }
}
