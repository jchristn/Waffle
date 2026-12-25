namespace Test.Shared.Server.Support
{
    using System;
    using System.Reflection;
    using System.Threading;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Errors;

    /// <summary>
    /// A database that cannot be reached while a test says so.
    /// </summary>
    public class FaultyDatabase : DispatchProxy
    {
        private static int _Away = 0;
        private static int _Refused = 0;
        private IDatabase? _Real = null;

        /// <summary>
        /// Whether every use of any faulty database fails. Default false.
        /// </summary>
        public static bool Away
        {
            get { return Volatile.Read(ref _Away) == 1; }
            set { Volatile.Write(ref _Away, value ? 1 : 0); }
        }

        /// <summary>
        /// Uses that failed since the start.
        /// </summary>
        public static int Refused
        {
            get { return Volatile.Read(ref _Refused); }
        }

        /// <summary>
        /// Wrap a database.
        /// </summary>
        /// <param name="real">Database.</param>
        /// <returns>Database that can be made to fail.</returns>
        public static IDatabase Around(IDatabase real)
        {
            ArgumentNullException.ThrowIfNull(real);
            IDatabase ret = Create<IDatabase, FaultyDatabase>();
            ((FaultyDatabase)(object)ret)._Real = real;
            return ret;
        }

        /// <inheritdoc />
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            ArgumentNullException.ThrowIfNull(targetMethod);
            if (Away)
            {
                Interlocked.Increment(ref _Refused);
                throw new ServerException(ErrorCodes.DatabaseUnavailable, "The database cannot be reached.");
            }
            return targetMethod.Invoke(_Real, args);
        }
    }
}
