namespace Waffle.Cli.Commands
{
    using System;

    /// <summary>
    /// A file in the journal folder, and whether it may be deleted. Immutable.
    /// </summary>
    public sealed class JournalFileInfo
    {
        /// <summary>
        /// Full path. Not blank.
        /// </summary>
        public string Path { get; }

        /// <summary>
        /// When the file was written last, in UTC.
        /// </summary>
        public DateTime WrittenUtc { get; }

        /// <summary>
        /// Size in bytes. Minimum 0.
        /// </summary>
        public long Bytes { get; }

        /// <summary>
        /// Model of the run, or empty when it is not known. Never null.
        /// </summary>
        public string Model { get; }

        /// <summary>
        /// Why the file must stay, or null for the journal of a run that nothing works on.
        /// </summary>
        public string? KeepReason { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="path">Full path. Not blank.</param>
        /// <param name="writtenUtc">Time of the last write. Any value is valid.</param>
        /// <param name="bytes">Size. Values below 0 count as 0.</param>
        /// <param name="model">Model, or null when it is not known.</param>
        /// <param name="keepReason">Why the file must stay, or null. Not blank.</param>
        /// <exception cref="ArgumentException">path or keepReason is blank.</exception>
        public JournalFileInfo(string path, DateTime writtenUtc, long bytes, string? model, string? keepReason)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            if (keepReason != null) ArgumentException.ThrowIfNullOrWhiteSpace(keepReason);
            Path = path;
            WrittenUtc = writtenUtc.Kind == DateTimeKind.Local ? writtenUtc.ToUniversalTime() : DateTime.SpecifyKind(writtenUtc, DateTimeKind.Utc);
            Bytes = Math.Max(0, bytes);
            Model = model ?? "";
            KeepReason = keepReason;
        }

        /// <summary>
        /// Time since the last write.
        /// </summary>
        /// <param name="utcNow">Current time in UTC.</param>
        /// <returns>Age. Zero when the file is dated in the future.</returns>
        public TimeSpan Age(DateTime utcNow)
        {
            return utcNow > WrittenUtc ? utcNow - WrittenUtc : TimeSpan.Zero;
        }
    }
}
