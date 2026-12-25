namespace Test.Shared.Hosting
{
    using System;
    using System.Text;

    /// <summary>
    /// A piece of a scripted response body.
    /// </summary>
    public sealed class ScriptedChunk
    {
        /// <summary>
        /// Bytes to deliver.
        /// </summary>
        public byte[] Data { get; }

        /// <summary>
        /// Wait before delivering them, in milliseconds. -1 waits until canceled.
        /// </summary>
        public int DelayMs { get; }

        /// <summary>
        /// Whether the connection breaks in place of this chunk.
        /// </summary>
        public bool Break { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="data">Bytes. Not null.</param>
        /// <param name="delayMs">Delay, at least -1.</param>
        /// <param name="broken">Whether the connection breaks here.</param>
        public ScriptedChunk(byte[] data, int delayMs = 0, bool broken = false)
        {
            ArgumentNullException.ThrowIfNull(data);
            ArgumentOutOfRangeException.ThrowIfLessThan(delayMs, -1);
            Data = data;
            DelayMs = delayMs;
            Break = broken;
        }

        /// <summary>
        /// A text chunk.
        /// </summary>
        /// <param name="text">Text. Not null.</param>
        /// <param name="delayMs">Delay, at least -1.</param>
        /// <returns>Chunk.</returns>
        public static ScriptedChunk Text(string text, int delayMs = 0)
        {
            ArgumentNullException.ThrowIfNull(text);
            return new ScriptedChunk(Encoding.UTF8.GetBytes(text), delayMs);
        }
    }
}
