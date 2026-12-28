namespace Waffle.Generators.Reasoning.Mistake
{
    using System.Collections.Generic;

    /// <summary>
    /// A rule about people: whoever meets the conditions has the property. A condition is met by the person, or by the
    /// partner of the person when it is one of the partner's.
    /// </summary>
    internal sealed class PersonRule
    {
        internal List<int> Own { get; }

        /// <summary>
        /// Property that the partner must have, or -1.
        /// </summary>
        internal int Partner { get; }

        internal int Then { get; }

        internal PersonRule(List<int> own, int partner, int then)
        {
            Own = Guard.NotNull(own);
            Partner = partner < 0 ? -1 : partner;
            Then = Guard.AtLeastZero(then);
        }

        // How many conditions are not met.
        internal int Missing(bool[,] known, int person, int partner)
        {
            int ret = Partner >= 0 && !known[partner, Partner] ? 1 : 0;
            foreach (int p in Own)
                if (!known[person, p]) ret++;
            return ret;
        }
    }
}
