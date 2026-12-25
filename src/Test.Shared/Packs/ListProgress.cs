namespace Test.Shared.Packs
{
    using System;
    using System.Collections.Generic;
    using Waffle.Packs;

    /// <summary>
    /// Adds each report to a list at once. Progress&lt;T&gt; would report later, on another thread.
    /// </summary>
    public sealed class ListProgress : IProgress<TaskResult>
    {
        private readonly List<TaskResult> _List;

        /// <summary>
        /// Create with the list to fill.
        /// </summary>
        /// <param name="list">List.</param>
        public ListProgress(List<TaskResult> list)
        {
            ArgumentNullException.ThrowIfNull(list);
            _List = list;
        }

        /// <inheritdoc />
        public void Report(TaskResult value)
        {
            lock (_List) _List.Add(value);
        }
    }
}
