namespace Test.Shared.GeneratorsHard
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// The functions of the longer programs of code.bug, written from their sentences and not from their source.
    /// </summary>
    internal static class BugFunctions
    {
        internal static List<long> Apply(string function, string sentence, List<long> xs)
        {
            List<long> n = HardCases.Numbers(sentence);
            List<int> places = Enumerable.Range(0, xs.Count).ToList();
            switch (function.Replace("_", "", StringComparison.Ordinal).ToLowerInvariant())
            {
                case "lift": return places.Select(i => i == 0 ? xs[0] : xs.Skip(i - 1).Take(2).Max()).ToList();
                case "runsums":
                    List<int> starts = places.Where(i => i == 0 || xs[i - 1] > xs[i]).ToList();
                    return starts.Select((s, k) => xs.Skip(s).Take((k + 1 < starts.Count ? starts[k + 1] : xs.Count) - s).Sum()).ToList();
                case "firstonly": return xs.Distinct().ToList();
                case "addlarger": return places.Select(i => xs[i] + xs.Take(i).TakeLast((int)n[0]).Count(x => x > xs[i])).ToList();
                case "ration":
                    long supply = n[0];
                    List<long> got = new List<long>();
                    foreach (long x in xs)
                    {
                        long gets = x <= supply ? x : supply;
                        got.Add(gets);
                        supply = supply - gets + n[1];
                        if (supply > n[0]) supply = n[0];
                    }
                    return got;
                case "freshminutes":
                    HashSet<long> covered = new HashSet<long>();
                    long every = HardCases.Numbers(sentence).First();
                    return places.Select(i => (long)Enumerable.Range(0, (int)Math.Max(0, xs[i])).Count(m => covered.Add(i * every + m))).ToList();
                case "weave":
                    List<long> front = xs.Take(xs.Count - xs.Count / 2).ToList();
                    List<long> rear = xs.Skip(front.Count).ToList();
                    return front.SelectMany((x, i) => rear.Skip(i).Take(1).Prepend(x)).ToList();
                case "ranks":
                    List<int> sorted = places.OrderBy(i => xs[i]).ThenBy(i => i).ToList();
                    return places.Select(i => (long)sorted.IndexOf(i) + 1).ToList();
                case "passon":
                    List<long> open = new List<long>(xs) { 0 };
                    foreach (int i in places)
                    {
                        if (open[i] <= n[0]) continue;
                        open[i + 1] += open[i] - n[0];
                        open[i] = n[0];
                    }
                    return open.Take(xs.Count).ToList();
                case "weigh": return new List<long> { places.Sum(i => xs.Skip(i).Sum()) };
                default: throw new InvalidOperationException("Unknown function " + function);
            }
        }
    }
}
