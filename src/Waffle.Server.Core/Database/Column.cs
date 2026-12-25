namespace Waffle.Server.Core.Database
{
    using System;

    internal sealed class Column<T> where T : class
    {
        internal string Name { get; }

        internal Func<T, object?> Get { get; }

        internal Action<T, RowReader, int> Set { get; }

        internal bool Detail { get; }

        internal Column(string name, Func<T, object?> get, Action<T, RowReader, int> set, bool detail = false)
        {
            Name = Require.NotBlank(name, nameof(name));
            Get = Require.NotNull(get, nameof(get));
            Set = Require.NotNull(set, nameof(set));
            Detail = detail;
        }
    }
}
