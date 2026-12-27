namespace Waffle.Ranking
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Finds groups of models that cannot be told apart. Thread safe (stateless).
    /// </summary>
    internal static class RankGroups
    {
        /// <summary>
        /// Cover every pair that cannot be told apart with a group in which no pair can.
        /// </summary>
        /// <param name="order">Models by score, the best first. Not null.</param>
        /// <param name="apart">Whether two models can be told apart, by their indexes. Not null.</param>
        /// <returns>Groups in the order of their best models. Every model is in at least one.</returns>
        internal static List<List<int>> Find(IReadOnlyList<int> order, bool[,] apart)
        {
            Guard.NotNull(order, nameof(order));
            Guard.NotNull(apart, nameof(apart));
            List<List<int>> ret = new List<List<int>>();
            for (int i = 0; i < order.Count; i++)
            {
                // The furthest first, so that a group takes in all that lie between.
                for (int j = order.Count - 1; j >= i; j--)
                {
                    int first = order[i];
                    int last = order[j];
                    if (apart[first, last] || ret.Any(g => g.Contains(first) && g.Contains(last))) continue;
                    // A model that is alone in its group is only kept when it is in no other.
                    List<int> group = new List<int> { first };
                    if (last != first) group.Add(last);
                    foreach (int other in order.Where(o => !group.Contains(o)).OrderBy(o => Distance(order, o, i, j)).ToList())
                        if (group.TrueForAll(g => !apart[g, other])) group.Add(other);
                    ret.Add(order.Where(group.Contains).ToList());
                }
            }
            return ret.OrderBy(g => Position(order, g[0])).ThenBy(g => Position(order, g[g.Count - 1])).ToList();
        }

        private static int Position(IReadOnlyList<int> order, int model)
        {
            for (int i = 0; i < order.Count; i++) if (order[i] == model) return i;
            return order.Count;
        }

        // Models between the two come first, in their order, then the nearest outside.
        private static int Distance(IReadOnlyList<int> order, int model, int from, int to)
        {
            int at = Position(order, model);
            return at < from ? from - at : at > to ? at - to : 0;
        }
    }
}
