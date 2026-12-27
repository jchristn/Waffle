namespace Waffle.Generators.Code.Edits
{
    using System.Collections.Generic;

    /// <summary>
    /// The edits read from a reply, or why it does not have the required format.
    /// </summary>
    public class FileEditReply
    {
        /// <summary>
        /// Edits in the order of the reply.
        /// </summary>
        public List<FileEdit> Edits { get; } = new List<FileEdit>();

        /// <summary>
        /// What is wrong with the format, or null.
        /// </summary>
        public string? Problem { get; set; } = null;
    }
}
