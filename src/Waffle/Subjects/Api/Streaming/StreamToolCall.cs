namespace Waffle.Subjects.Api.Streaming
{
    using System.Text;

    /// <summary>
    /// A tool call being assembled.
    /// </summary>
    internal sealed class StreamToolCall
    {
        private int _Index = 0;

        internal int Index
        {
            get { return _Index; }
            set { _Index = Guard.AtLeastZero(value); }
        }

        internal string? Id { get; set; }

        internal string? Name { get; set; }

        internal StringBuilder Arguments { get; } = new StringBuilder();
    }
}
