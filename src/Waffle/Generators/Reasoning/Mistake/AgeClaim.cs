namespace Waffle.Generators.Reasoning.Mistake
{
    /// <summary>
    /// The first building is at least so many years older than the second. A number below zero says that the second is at most
    /// that many years older than the first.
    /// </summary>
    internal sealed class AgeClaim
    {
        internal int First { get; }

        internal int Second { get; }

        internal int Years { get; }

        internal AgeClaim(int first, int second, int years)
        {
            First = Guard.AtLeastZero(first);
            Second = Guard.AtLeastZero(second);
            Years = years;
        }
    }
}
