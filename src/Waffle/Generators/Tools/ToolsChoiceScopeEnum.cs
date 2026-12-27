namespace Waffle.Generators.Tools
{
    /// <summary>
    /// Which documents a tool of tools.choice works on.
    /// </summary>
    internal enum ToolsChoiceScopeEnum
    {
        /// <summary>
        /// One document.
        /// </summary>
        One,

        /// <summary>
        /// The documents directly in a folder.
        /// </summary>
        Folder,

        /// <summary>
        /// The documents in a folder and everything below it.
        /// </summary>
        Tree,

        /// <summary>
        /// The documents of a person.
        /// </summary>
        Owner,

        /// <summary>
        /// The documents with a tag.
        /// </summary>
        Tag
    }
}
