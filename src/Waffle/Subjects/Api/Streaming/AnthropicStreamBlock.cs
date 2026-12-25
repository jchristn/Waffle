namespace Waffle.Subjects.Api.Streaming
{
    using System.Text;
    using System.Text.Json.Nodes;

    /// <summary>
    /// A content block of an Anthropic message being assembled.
    /// </summary>
    internal sealed class AnthropicStreamBlock
    {
        internal JsonObject Start { get; }

        internal StringBuilder Text { get; } = new StringBuilder();

        internal StringBuilder Input { get; } = new StringBuilder();

        internal StringBuilder Thinking { get; } = new StringBuilder();

        internal string? Signature { get; set; }

        internal AnthropicStreamBlock(JsonObject start)
        {
            Start = Guard.NotNull(start, nameof(start));
        }
    }
}
