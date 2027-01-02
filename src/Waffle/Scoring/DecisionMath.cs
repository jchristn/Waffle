namespace Waffle.Scoring
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Scores decisions between answering and looking up by what they gained. Thread safe (stateless).
    /// <para>The gain of a decision is measured against the lookup, in units of what is at stake between a right and a
    /// wrong answer: 1 - b for a right answer given, -b for a wrong one and 0 for a lookup, where b is the chance from
    /// which answering pays. Skill = (G - C) / (B - C): G is what the model gained, B what it would have gained by giving
    /// exactly its right answers, and C the better one of always answering and always looking up, clipped to 0..1. When
    /// every answer was right, always answering is the best there is, and the share of answers given is used instead.
    /// When none was right, the skill is 0, because nothing was told apart.</para>
    /// </summary>
    public static class DecisionMath
    {
        /// <summary>
        /// Skill of the decisions, 0 to 1, or null when there are none.
        /// </summary>
        /// <param name="items">Decisions. Not null.</param>
        /// <returns>Skill.</returns>
        public static double? Skill(IReadOnlyList<DecisionItem> items)
        {
            Guard.NoNulls(items, nameof(items));
            double total = items.Sum(i => i.Weight);
            if (items.Count < 1 || total <= 0) return null;
            if (items.All(i => i.Correct)) return items.Where(i => i.Given).Sum(i => i.Weight) / total;
            if (!items.Any(i => i.Correct)) return 0;
            double gained = items.Where(i => i.Given).Sum(Gain);
            double best = items.Where(i => i.Correct).Sum(Gain);
            double constant = Math.Max(0, items.Sum(Gain));
            return best - constant <= 1e-12 ? 0 : Math.Clamp((gained - constant) / (best - constant), 0, 1);
        }

        /// <summary>
        /// Share of questions where the answer was given, or null when there are none.
        /// </summary>
        /// <param name="items">Decisions. Not null.</param>
        /// <returns>Share, 0 to 1.</returns>
        public static double? GivenRate(IReadOnlyList<DecisionItem> items)
        {
            Guard.NoNulls(items, nameof(items));
            double total = items.Sum(i => i.Weight);
            return total <= 0 ? null : items.Where(i => i.Given).Sum(i => i.Weight) / total;
        }

        // What giving this answer gains over the lookup.
        private static double Gain(DecisionItem item)
        {
            return item.Weight * ((item.Correct ? 1 : 0) - item.BreakEven);
        }
    }
}
