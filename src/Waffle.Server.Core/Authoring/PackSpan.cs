namespace Waffle.Server.Core.Authoring
{
    /// <summary>
    /// Place of one entry of an object or a list in the bytes of a document.
    /// </summary>
    internal sealed class PackSpan
    {
        /// <summary>
        /// First byte: of the name for a field, otherwise of the value.
        /// </summary>
        internal int Start { get; }

        /// <summary>
        /// First byte of the value.
        /// </summary>
        internal int ValueStart { get; }

        /// <summary>
        /// Byte after the value.
        /// </summary>
        internal int End { get; }

        /// <summary>
        /// Name of a field, or null in a list.
        /// </summary>
        internal string? Name { get; }

        /// <summary>
        /// Whether there are comments in the value.
        /// </summary>
        internal bool HasComments { get; }

        /// <summary>
        /// Create.
        /// </summary>
        /// <param name="name">Name, or null.</param>
        /// <param name="start">First byte.</param>
        /// <param name="valueStart">First byte of the value.</param>
        /// <param name="end">Byte after the value.</param>
        /// <param name="hasComments">Whether there are comments in the value.</param>
        internal PackSpan(string? name, int start, int valueStart, int end, bool hasComments)
        {
            Name = name;
            Start = Require.Range(start, 0, int.MaxValue, nameof(start));
            ValueStart = Require.Range(valueStart, start, int.MaxValue, nameof(valueStart));
            End = Require.Range(end, valueStart, int.MaxValue, nameof(end));
            HasComments = hasComments;
        }
    }
}
