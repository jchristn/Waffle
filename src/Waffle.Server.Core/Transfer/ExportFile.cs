namespace Waffle.Server.Core.Transfer
{
    using System.IO;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// A finished export.
    /// </summary>
    public sealed class ExportFile
    {
        /// <summary>
        /// Download name.
        /// </summary>
        public string FileName { get; }

        /// <summary>
        /// Size and type.
        /// </summary>
        public Payload Payload { get; }

        /// <summary>
        /// Content. The receiver disposes it.
        /// </summary>
        public Stream Content { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="fileName">Download name.</param>
        /// <param name="payload">Size and type.</param>
        /// <param name="content">Content.</param>
        public ExportFile(string fileName, Payload payload, Stream content)
        {
            FileName = Require.NotBlank(fileName, nameof(fileName));
            Payload = Require.NotNull(payload, nameof(payload));
            Content = Require.NotNull(content, nameof(content));
        }
    }
}
