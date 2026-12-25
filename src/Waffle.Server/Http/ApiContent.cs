namespace Waffle.Server.Http
{
    using System.Collections.Generic;
    using System.IO;
    using Waffle.Server.Core;

    /// <summary>
    /// A response that is not JSON for a type: a file, text or captured content.
    /// </summary>
    public sealed class ApiContent
    {
        /// <summary>
        /// Bytes to send. The dispatcher disposes the stream.
        /// </summary>
        public Stream Body { get; }

        /// <summary>
        /// Number of bytes.
        /// </summary>
        public long Length { get; }

        /// <summary>
        /// Media type.
        /// </summary>
        public string ContentType { get; }

        /// <summary>
        /// More response headers.
        /// </summary>
        public Dictionary<string, string> Headers { get; } = new Dictionary<string, string>();

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="body">Bytes.</param>
        /// <param name="length">Number of bytes, 0 or more.</param>
        /// <param name="contentType">Media type.</param>
        public ApiContent(Stream body, long length, string contentType)
        {
            Body = Require.NotNull(body, nameof(body));
            Length = Require.Range(length, 0L, System.Int64.MaxValue, nameof(length));
            ContentType = Require.NotBlank(contentType, nameof(contentType));
        }

        /// <summary>
        /// Send bytes.
        /// </summary>
        /// <param name="body">Bytes.</param>
        /// <param name="contentType">Media type.</param>
        /// <returns>Content.</returns>
        public static ApiContent From(byte[] body, string contentType)
        {
            Require.NotNull(contentType, nameof(contentType));
            Require.NotNull(body, nameof(body));
            return new ApiContent(new MemoryStream(body, false), body.LongLength, contentType);
        }

        /// <summary>
        /// Make a browser save the content instead of showing it, so that captured HTML never runs.
        /// </summary>
        /// <param name="fileName">Suggested name.</param>
        /// <returns>This content.</returns>
        public ApiContent AsAttachment(string fileName)
        {
            Require.NotBlank(fileName, nameof(fileName));
            Headers["Content-Disposition"] = "attachment; filename*=UTF-8''" + System.Uri.EscapeDataString(fileName);
            Headers["X-Content-Type-Options"] = "nosniff";
            Headers["Content-Security-Policy"] = "sandbox; default-src 'none'";
            return this;
        }
    }
}
