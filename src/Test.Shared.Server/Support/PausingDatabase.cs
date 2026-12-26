namespace Test.Shared.Server.Support
{
    using System;
    using System.Reflection;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// A database that lets a test do something after a runner or a pack was read and before the reader goes on.
    /// </summary>
    public class PausingDatabase : DispatchProxy
    {
        private object? _Real = null;
        private PausingDatabase? _Owner = null;
        private Func<Task>? _Then = null;
        private string _List = "";

        /// <summary>
        /// Wrap a database.
        /// </summary>
        /// <param name="real">Database.</param>
        /// <returns>Database whose reads of runners and packs can be held.</returns>
        public static IDatabase Around(IDatabase real)
        {
            ArgumentNullException.ThrowIfNull(real);
            IDatabase ret = Create<IDatabase, PausingDatabase>();
            ((PausingDatabase)(object)ret)._Real = real;
            return ret;
        }

        /// <summary>
        /// Hold the next read of one row until something is done.
        /// </summary>
        /// <param name="database">Database of <see cref="Around"/>.</param>
        /// <param name="list"><c>Runners</c> or <c>Packs</c>.</param>
        /// <param name="then">What to do before the reader gets its row.</param>
        public static void HoldNext(IDatabase database, string list, Func<Task> then)
        {
            ArgumentNullException.ThrowIfNull(database);
            ArgumentException.ThrowIfNullOrWhiteSpace(list);
            ArgumentNullException.ThrowIfNull(then);
            PausingDatabase proxy = (PausingDatabase)(object)database;
            proxy._List = list;
            Volatile.Write(ref proxy._Then, then);
        }

        /// <inheritdoc />
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            ArgumentNullException.ThrowIfNull(targetMethod);
            object? ret = targetMethod.Invoke(_Real, args);
            if (targetMethod.Name == "get_Runners") return Held((IEntityMethods<Runner>)ret!, "Runners");
            if (targetMethod.Name == "get_Packs") return Held((IEntityMethods<Pack>)ret!, "Packs");
            if (_Owner != null && targetMethod.Name == "ReadAsync" && _Owner._List == _List && Volatile.Read(ref _Owner._Then) != null)
            {
                Func<Task>? then = Interlocked.Exchange(ref _Owner._Then, null);
                if (then != null && ret is Task<Runner?> runner) return AfterAsync(runner, then);
                if (then != null && ret is Task<Pack?> pack) return AfterAsync(pack, then);
            }
            return ret;
        }

        private IEntityMethods<T> Held<T>(IEntityMethods<T> real, string list) where T : class, IEntity, new()
        {
            IEntityMethods<T> ret = Create<IEntityMethods<T>, PausingDatabase>();
            PausingDatabase proxy = (PausingDatabase)(object)ret;
            proxy._Real = real;
            proxy._Owner = this;
            proxy._List = list;
            return ret;
        }

        private static async Task<T?> AfterAsync<T>(Task<T?> read, Func<Task> then) where T : class
        {
            T? row = await read.ConfigureAwait(false);
            await then().ConfigureAwait(false);
            return row;
        }
    }
}
