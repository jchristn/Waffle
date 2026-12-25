namespace Waffle.Hashing
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A small deterministic random generator (SplitMix64) whose sequence is identical on every platform and runtime
    /// version. Not thread safe: give each thread its own instance.
    /// </summary>
    public class SeededRandom
    {
        private ulong _State;

        /// <summary>
        /// Instantiate with a seed.
        /// </summary>
        /// <param name="seed">Seed. Any value is valid.</param>
        public SeededRandom(ulong seed)
        {
            _State = seed;
        }

        /// <summary>
        /// Instantiate from a run seed and string parts (for example the template id and variant), hashed with FNV-1a.
        /// </summary>
        /// <param name="seed">Run seed. Any value is valid.</param>
        /// <param name="parts">Parts that make the stream unique.</param>
        /// <returns>Generator.</returns>
        public static SeededRandom From(long seed, params string?[] parts)
        {
            ArgumentNullException.ThrowIfNull(parts);
            return new SeededRandom(Fnv1a.Combine(seed, parts));
        }

        /// <summary>
        /// Next 64-bit value.
        /// </summary>
        /// <returns>Value.</returns>
        public ulong NextUInt64()
        {
            _State += 0x9E3779B97F4A7C15UL;
            ulong z = _State;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        /// <summary>
        /// Integer in [0, maxExclusive).
        /// </summary>
        /// <param name="maxExclusive">Exclusive upper bound, at least 1.</param>
        /// <returns>Value.</returns>
        /// <exception cref="ArgumentOutOfRangeException">Bound below 1.</exception>
        public int Next(int maxExclusive)
        {
            if (maxExclusive < 1) throw new ArgumentOutOfRangeException(nameof(maxExclusive), "Upper bound must be at least 1.");
            return (int)(NextUInt64() % (ulong)maxExclusive);
        }

        /// <summary>
        /// Integer in [minInclusive, maxInclusive].
        /// </summary>
        /// <param name="minInclusive">Lower bound.</param>
        /// <param name="maxInclusive">Upper bound, at least the lower bound.</param>
        /// <returns>Value.</returns>
        /// <exception cref="ArgumentOutOfRangeException">Upper bound below lower bound.</exception>
        public int Range(int minInclusive, int maxInclusive)
        {
            if (maxInclusive < minInclusive) throw new ArgumentOutOfRangeException(nameof(maxInclusive), "Upper bound must not be below the lower bound.");
            if ((long)maxInclusive - minInclusive >= Int32.MaxValue) throw new ArgumentOutOfRangeException(nameof(maxInclusive), "The range must have fewer than " + Int32.MaxValue + " values.");
            return minInclusive + Next(maxInclusive - minInclusive + 1);
        }

        /// <summary>
        /// Double in [0, 1).
        /// </summary>
        /// <returns>Value.</returns>
        public double NextDouble()
        {
            return (NextUInt64() >> 11) * (1.0 / 9007199254740992.0);
        }

        /// <summary>
        /// Pick one element.
        /// </summary>
        /// <typeparam name="T">Element type.</typeparam>
        /// <param name="items">Items, at least one.</param>
        /// <returns>Element.</returns>
        /// <exception cref="ArgumentException">No items.</exception>
        public T Pick<T>(IReadOnlyList<T> items)
        {
            ArgumentNullException.ThrowIfNull(items);
            if (items.Count < 1) throw new ArgumentException("Cannot pick from an empty list.", nameof(items));
            return items[Next(items.Count)];
        }

        /// <summary>
        /// Return a shuffled copy (Fisher-Yates).
        /// </summary>
        /// <typeparam name="T">Element type.</typeparam>
        /// <param name="items">Items.</param>
        /// <returns>Shuffled copy.</returns>
        public List<T> Shuffle<T>(IEnumerable<T> items)
        {
            ArgumentNullException.ThrowIfNull(items);
            List<T> list = new List<T>(items);
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Next(i + 1);
                T tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
            return list;
        }

        /// <summary>
        /// Pick count distinct elements, in random order.
        /// </summary>
        /// <typeparam name="T">Element type.</typeparam>
        /// <param name="items">Items.</param>
        /// <param name="count">How many, at most the item count.</param>
        /// <returns>Sample.</returns>
        /// <exception cref="ArgumentOutOfRangeException">Count larger than the item count.</exception>
        public List<T> Sample<T>(IReadOnlyList<T> items, int count)
        {
            ArgumentNullException.ThrowIfNull(items);
            if (count < 0 || count > items.Count) throw new ArgumentOutOfRangeException(nameof(count), "Sample size " + count + " is outside 0.." + items.Count + ".");
            List<T> shuffled = Shuffle(items);
            return shuffled.GetRange(0, count);
        }
    }
}
