namespace Waffle.Generators.Reasoning
{
    using System;
    using System.Collections.Generic;
    using Waffle.Generators.Text;

    /// <summary>
    /// One statement about the time of a runner: a number of minutes, a distance from another runner, or the middle between two.
    /// </summary>
    internal sealed class RaceStatement
    {
        // Who the statement gives the time of, and whom it takes it from (-1 for nobody).
        internal int Runner = 0;
        internal int From = -1;
        internal int And = -1;
        // Minutes: the time itself, or the distance, which is negative for a faster runner.
        internal int Minutes = 0;
        internal int Wording = 0;

        internal RaceStatement Copy()
        {
            return new RaceStatement { Runner = Runner, From = From, And = And, Minutes = Minutes, Wording = Wording };
        }

        internal string Text(IReadOnlyList<string> people)
        {
            Guard.NotNull(people, nameof(people));
            string who = people[Runner];
            int n = Math.Abs(Minutes);
            string minutes = CaseKit.I(n) + (n == 1 ? " minute" : " minutes");
            if (From < 0) return who + " needed " + minutes + ".";
            if (And >= 0) return "The time of " + who + " was exactly halfway between those of " + people[From] + " and " + people[And] + ".";
            bool slower = Minutes > 0;
            switch (Wording % 3)
            {
                case 0: return who + " finished " + minutes + (slower ? " after " : " before ") + people[From] + ".";
                case 1: return people[From] + " was " + minutes + (slower ? " faster" : " slower") + " than " + who + ".";
                default: return who + " needed " + minutes + (slower ? " more" : " less") + " than " + people[From] + ".";
            }
        }
    }
}
