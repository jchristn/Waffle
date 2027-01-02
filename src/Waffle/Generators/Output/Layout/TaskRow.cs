namespace Waffle.Generators.Output.Layout
{
    using System;

    /// <summary>
    /// A task in the data of a report.
    /// </summary>
    internal sealed class TaskRow
    {
        internal string Name { get; }
        internal string Owner { get; }
        internal DateOnly Due { get; }
        internal int Hours { get; }
        internal bool Done { get; }

        internal TaskRow(string name, string owner, DateOnly due, int hours, bool done)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Owner = owner ?? throw new ArgumentNullException(nameof(owner));
            Due = due;
            Hours = Guard.AtLeastZero(hours);
            Done = done;
        }
    }
}
