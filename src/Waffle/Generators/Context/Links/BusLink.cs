namespace Waffle.Generators.Context.Links
{
    using System;

    /// <summary>
    /// A direct bus from one place to another, in one direction.
    /// </summary>
    internal sealed class BusLink
    {
        internal int From { get; }

        internal int To { get; }

        internal BusLink(int from, int to)
        {
            From = Guard.AtLeastZero(from);
            To = Guard.AtLeastZero(to);
            if (from == to) throw new ArgumentException("A bus must lead to another place.", nameof(to));
        }
    }
}
