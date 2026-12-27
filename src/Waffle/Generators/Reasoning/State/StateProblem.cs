namespace Waffle.Generators.Reasoning.State
{
    /// <summary>
    /// A list of operations, the question about the state after them, and the answers.
    /// </summary>
    internal sealed class StateProblem
    {
        internal string Text { get; }

        /// <summary>
        /// Kind of the answer, as the computedAnswer checker names it.
        /// </summary>
        internal string Kind { get; }

        internal string Expected { get; }

        internal string Slip { get; }

        internal string? Options { get; }

        internal StateProblem(string text, string kind, string expected, string slip, string? options)
        {
            Text = text;
            Kind = kind;
            Expected = expected;
            Slip = slip;
            Options = options;
        }
    }
}
