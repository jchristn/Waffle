namespace Waffle.Server.Core.Content
{
    /// <summary>
    /// Content written to the store.
    /// </summary>
    public sealed class ContentItem
    {
        /// <summary>
        /// SHA-256 of the content in lower case hexadecimal digits.
        /// </summary>
        public string Hash { get; }

        /// <summary>
        /// Size in bytes.
        /// </summary>
        public long SizeBytes { get; }

        /// <summary>
        /// Compressed size on disk in bytes.
        /// </summary>
        public long StoredBytes { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="hash">SHA-256.</param>
        /// <param name="sizeBytes">Size, 0 or more.</param>
        /// <param name="storedBytes">Size on disk, 0 or more.</param>
        public ContentItem(string hash, long sizeBytes, long storedBytes)
        {
            Hash = Require.NotBlank(hash, nameof(hash));
            SizeBytes = Require.AtLeastZero(sizeBytes);
            StoredBytes = Require.AtLeastZero(storedBytes);
        }
    }
}
