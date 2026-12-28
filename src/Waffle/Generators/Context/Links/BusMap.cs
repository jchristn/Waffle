namespace Waffle.Generators.Context.Links
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Hashing;

    /// <summary>
    /// Places and the direct buses between them. Places are numbers in the order of the alphabet.
    /// </summary>
    internal sealed class BusMap
    {
        private readonly List<SortedSet<int>> _Out;

        internal int Places
        {
            get { return _Out.Count; }
        }

        /// <summary>
        /// Every bus, by place of departure.
        /// </summary>
        internal IEnumerable<BusLink> Links
        {
            get { return _Out.SelectMany((to, from) => to.Select(t => new BusLink(from, t))); }
        }

        // A random map. The number of buses that leave a place is drawn from the list degrees.
        internal BusMap(SeededRandom random, int places, IReadOnlyList<int> degrees)
        {
            ArgumentNullException.ThrowIfNull(random);
            ArgumentNullException.ThrowIfNull(degrees);
            _Out = Enumerable.Range(0, places).Select(i => new SortedSet<int>()).ToList();
            for (int from = 0; from < places; from++)
            {
                int wanted = random.Pick(degrees);
                while (_Out[from].Count < wanted)
                {
                    int to = random.Next(places);
                    if (to != from) _Out[from].Add(to);
                }
            }
        }

        internal bool Runs(int from, int to)
        {
            return _Out[from].Contains(to);
        }

        // The fewest buses from a place to every other, or to that place from every other; -1 where there is no way.
        internal int[] Distances(int start, bool against)
        {
            int[] ret = new int[Places];
            Array.Fill(ret, -1);
            ret[start] = 0;
            List<int> now = new List<int> { start };
            for (int far = 1; now.Count > 0; far++)
            {
                List<int> next = new List<int>();
                foreach (int p in now)
                {
                    IEnumerable<int> near = against ? Enumerable.Range(0, Places).Where(o => _Out[o].Contains(p)) : _Out[p];
                    foreach (int o in near.Where(o => ret[o] < 0))
                    {
                        ret[o] = far;
                        next.Add(o);
                    }
                }
                now = next;
            }
            return ret;
        }

        // Whether a way of exactly this many buses leads to a place that fewer reach too.
        internal bool HasDetour(int start, bool against, int buses)
        {
            int[] near = Distances(start, against);
            HashSet<int> now = new HashSet<int> { start };
            for (int i = 0; i < buses; i++)
                now = Links.Where(l => now.Contains(against ? l.To : l.From)).Select(l => against ? l.From : l.To).ToHashSet();
            return now.Any(p => near[p] < buses);
        }

        // The places of a walk that never comes back to a place: always on to the first place in the alphabet or, when turns is
        // set, to the last one with every second bus. Null when it ends early.
        internal List<int>? Walk(int start, int buses, bool turns)
        {
            List<int> ret = new List<int> { start };
            while (ret.Count <= buses)
            {
                List<int> open = _Out[ret[^1]].Where(p => !ret.Contains(p)).ToList();
                if (open.Count < 1) return null;
                ret.Add(turns && ret.Count % 2 == 0 ? open[^1] : open[0]);
            }
            return ret;
        }

        // How many places of a walk leave a choice, and how many choices would be others if places could come twice.
        internal int Choices(List<int> walk)
        {
            return walk.Take(walk.Count - 1).Count(p => _Out[p].Count > 1);
        }

        internal int Returns(List<int> walk, bool turns)
        {
            int ret = 0;
            for (int i = 0; i + 1 < walk.Count; i++)
                if ((turns && i % 2 == 1 ? _Out[walk[i]].Max : _Out[walk[i]].Min) != walk[i + 1]) ret++;
            return ret;
        }
    }
}
