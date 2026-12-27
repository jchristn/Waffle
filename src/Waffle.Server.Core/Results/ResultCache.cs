namespace Waffle.Server.Core.Results
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;

    /// <summary>
    /// Keeps the last results of a computation that takes a while. A key must name everything the result depends on, because a result is
    /// never thrown away for its age. Results must not be changed. Thread safe.
    /// </summary>
    /// <typeparam name="T">Type of a result.</typeparam>
    internal sealed class ResultCache<T> where T : class
    {
        private readonly object _Lock = new object();
        private readonly int _Size;
        private readonly LinkedList<KeyValuePair<string, T>> _Results = new LinkedList<KeyValuePair<string, T>>();

        internal ResultCache(int size)
        {
            _Size = Math.Max(1, size);
        }

        /// <summary>
        /// Get a result, or compute it. Two callers at once may both compute it.
        /// </summary>
        /// <param name="key">What the result depends on.</param>
        /// <param name="compute">Computes it.</param>
        /// <returns>Result.</returns>
        internal async Task<T> GetAsync(string key, Func<Task<T>> compute)
        {
            Require.NotNull(key, nameof(key));
            Require.NotNull(compute, nameof(compute));
            lock (_Lock)
            {
                LinkedListNode<KeyValuePair<string, T>>? found = Find(key);
                if (found != null)
                {
                    _Results.Remove(found);
                    _Results.AddFirst(found);
                    return found.Value.Value;
                }
            }
            T ret = await compute().ConfigureAwait(false);
            lock (_Lock)
            {
                if (Find(key) == null) _Results.AddFirst(new KeyValuePair<string, T>(key, ret));
                while (_Results.Count > _Size) _Results.RemoveLast();
            }
            return ret;
        }

        private LinkedListNode<KeyValuePair<string, T>>? Find(string key)
        {
            for (LinkedListNode<KeyValuePair<string, T>>? node = _Results.First; node != null; node = node.Next) if (node.Value.Key == key) return node;
            return null;
        }
    }
}
