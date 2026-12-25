namespace Waffle.Subjects.Api.Streaming
{
    using System.Text;

    /// <summary>
    /// A tool call being assembled.
    /// </summary>
    internal sealed class StreamToolCall
    {
        internal int Index { get; set; } = 0;

        internal string? Id { get; set; }

        internal string? Name { get; set; }

        internal StringBuilder Arguments { get; } = new StringBuilder();
    }
}
