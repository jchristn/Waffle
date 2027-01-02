namespace Waffle.Generators.Output.Layout
{
    using System;

    /// <summary>
    /// A task in the data of a report.
    /// </summary>
    internal sealed class TaskRow
    {
        internal string Name { get; init; } = "";
        internal string Owner { get; init; } = "";
        internal DateOnly Due { get; init; }
        internal int Hours { get; init; }
        internal bool Done { get; init; }
    }
}
