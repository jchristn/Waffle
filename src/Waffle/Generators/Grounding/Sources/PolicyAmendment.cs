namespace Waffle.Generators.Grounding.Sources
{
    using System.Collections.Generic;
    using Waffle.Generators.Grounding.Levels;

    /// <summary>
    /// A dated amendment of a policy.
    /// </summary>
    internal sealed class PolicyAmendment
    {
        /// <summary>
        /// First day, as a day of the year.
        /// </summary>
        internal int Start { get; }

        /// <summary>
        /// Last day, or 0 when it has no end.
        /// </summary>
        internal int End { get; }

        /// <summary>
        /// Number of the amendment that it withdraws, counted from 1, or 0.
        /// </summary>
        internal int Withdraws { get; }

        internal List<PolicyChange> Changes { get; } = new List<PolicyChange>();

        internal PolicyAmendment(int start, int end, int withdraws)
        {
            Start = start;
            End = end;
            Withdraws = withdraws;
        }

        internal string Period(int year)
        {
            return "Starts on " + GroundKit.Date(year, Start) + (End > 0 ? " and ends on " + GroundKit.Date(year, End) : "") + ".";
        }
    }
}
