namespace Test.Shared.Server.Support
{
    using System;
    using System.Reflection;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// A database that lets a test do something after a runner was read and before the reader goes on.
    /// </summary>
    public class PausingDatabase : DispatchProxy
    {
        private object? _Real = null;
        private PausingDatabase? _Owner = null;
        private Func<Task>? _Then = null;

        /// <summary>
        /// Wrap a database.
        /// </summary>
        /// <param name="real">Database.</param>
        /// <returns>Database whose reads of runners can be held.</returns>
        public static IDatabase Around(IDatabase real)
        {
            ArgumentNullException.ThrowIfNull(real);
            IDatabase ret = Create<IDatabase, PausingDatabase>();
            ((PausingDatabase)(object)ret)._Real = real;
            return ret;
        }

        /// <summary>
        /// Hold the next read of a runner until something is done.
        /// </summary>
        /// <param name="database">Database of <see cref="Around"/>.</param>
        /// <param name="then">What to do before the reader gets its row.</param>
        public static void HoldNext(IDatabase database, Func<Task> then)
        {
            ArgumentNullException.ThrowIfNull(database);
            ArgumentNullException.ThrowIfNull(then);
            Volatile.Write(ref ((PausingDatabase)(object)database)._Then, then);
        }

        /// <inheritdoc />
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            ArgumentNullException.ThrowIfNull(targetMethod);
            object? ret = targetMethod.Invoke(_Real, args);
            if (ret is IEntityMethods<Runner> runners && targetMethod.Name == "get_Runners")
            {
                IEntityMethods<Runner> held = Create<IEntityMethods<Runner>, PausingDatabase>();
                PausingDatabase proxy = (PausingDatabase)(object)held;
                proxy._Real = runners;
                proxy._Owner = this;
                return held;
            }
            if (_Owner != null && targetMethod.Name == "ReadAsync" && ret is Task<Runner?> read)
            {
                Func<Task>? then = Interlocked.Exchange(ref _Owner._Then, null);
                if (then != null) return AfterAsync(read, then);
            }
            return ret;
        }

        private static async Task<Runner?> AfterAsync(Task<Runner?> read, Func<Task> then)
        {
            Runner? row = await read.ConfigureAwait(false);
            await then().ConfigureAwait(false);
            return row;
        }
    }
}
