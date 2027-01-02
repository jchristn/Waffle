namespace Waffle.Generators.Prose
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Exceptions;

    /// <summary>
    /// A requirement on the sizes of worker pools. Written for the specMet checker as the kind, the pools and a number, separated by blanks.
    /// </summary>
    internal sealed class PoolRule
    {
        private readonly List<string> _Pools;

        // Kinds: min, max, times (the first is n times the second), more (the first has at least n more than the second), multiple, sum, summax, different.
        internal PoolRule(string kind, List<string> pools, int number)
        {
            Kind = Guard.NotBlank(kind, nameof(kind));
            _Pools = Guard.NoNulls(pools, nameof(pools));
            Number = Guard.AtLeastZero(number);
        }

        internal string Kind { get; }

        internal int Number { get; }

        internal List<string> Pools
        {
            get { return _Pools; }
        }

        internal static PoolRule Parse(string text)
        {
            string[] parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            int number;
            if (parts.Length != 3 || !Int32.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out number)) throw new GraderException("'" + text + "' is no rule of the form 'kind pool,pool number'.");
            return new PoolRule(parts[0], parts[1].Split(',').ToList(), number);
        }

        internal string Code()
        {
            return Kind + " " + String.Join(",", _Pools) + " " + Number.ToString(CultureInfo.InvariantCulture);
        }

        // Whether the sizes meet the rule. A pool without a size does not break it yet.
        internal bool Holds(IReadOnlyDictionary<string, int> sizes)
        {
            List<int> v = new List<int>();
            foreach (string p in _Pools)
            {
                int size;
                if (sizes.TryGetValue(p, out size)) v.Add(size);
                else if (Kind != "min" && Kind != "max" && Kind != "different") return true;
            }
            switch (Kind)
            {
                case "min": return v.All(x => x >= Number);
                case "max": return v.All(x => x <= Number);
                case "times": return v[0] == Number * v[1];
                case "more": return v[0] >= v[1] + Number;
                case "multiple": return v[0] % Math.Max(1, Number) == 0;
                case "sum": return v.Sum() == Number;
                case "summax": return v.Sum() <= Number;
                case "different": return v.Distinct().Count() == v.Count;
                default: throw new GraderException("'" + Kind + "' is no kind of rule.");
            }
        }

        // Whether sizes from low to high for the pools without one can still meet the rule. Rules out early what cannot work.
        internal bool CanHold(IReadOnlyDictionary<string, int> sizes, int low, int high)
        {
            int known = 0;
            int open = 0;
            foreach (string p in _Pools)
            {
                int size;
                if (sizes.TryGetValue(p, out size)) known += size;
                else open++;
            }
            if (open < 1) return true;
            if (Kind == "sum") return known + open * low <= Number && known + open * high >= Number;
            if (Kind == "summax") return known + open * low <= Number;
            if (Kind != "more" && Kind != "times") return true;
            int first = sizes.ContainsKey(_Pools[0]) ? sizes[_Pools[0]] : high;
            int second = sizes.ContainsKey(_Pools[1]) ? sizes[_Pools[1]] : low;
            return Kind == "more" ? first >= second + Number : first >= Number * second;
        }

        // The requirement as a sentence of the specification.
        internal string Sentence(int pools)
        {
            string n = Number.ToString(CultureInfo.InvariantCulture);
            string all = _Pools.Count == pools ? "All pools together" : "The " + String.Join(", ", _Pools.Take(_Pools.Count - 1)) + " and " + _Pools[_Pools.Count - 1] + " pools together";
            switch (Kind)
            {
                case "min": return "Every pool has at least " + n + " workers.";
                case "max": return "Every pool has at most " + n + " workers.";
                case "times": return "The " + _Pools[0] + " pool has exactly " + (Number == 2 ? "twice" : Number == 3 ? "three times" : n + " times") + " as many workers as the " + _Pools[1] + " pool.";
                case "more": return "The " + _Pools[0] + " pool has at least " + n + (Number == 1 ? " worker" : " workers") + " more than the " + _Pools[1] + " pool.";
                case "multiple": return "The number of workers in the " + _Pools[0] + " pool is a multiple of " + n + ".";
                case "sum": return all + " have exactly " + n + " workers.";
                case "summax": return all + " have at most " + n + " workers.";
                case "different": return "No two pools have the same number of workers.";
                default: throw new GraderException("'" + Kind + "' is no kind of rule.");
            }
        }
    }
}
