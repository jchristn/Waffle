namespace Waffle.Subjects.ToolServer
{
    using Waffle.Cases;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// A call that a tool server has carried out.
    /// </summary>
    internal sealed class ServedCall
    {
        internal int Turn { get; }

        internal ToolCall Call { get; }

        internal ToolExecutionResult Result { get; }

        internal double DurationMs { get; }

        internal ServedCall(int turn, ToolCall call, ToolExecutionResult result, double durationMs)
        {
            Turn = Guard.AtLeastZero(turn);
            Call = Guard.NotNull(call);
            Result = Guard.NotNull(result);
            DurationMs = Guard.AtLeastZero(durationMs);
        }
    }
}
