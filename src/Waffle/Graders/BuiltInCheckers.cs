namespace Waffle.Graders
{
    using System;
    using Waffle.Graders.Checkers;

    /// <summary>
    /// Registers the general built-in checkers: csvRoundTrip, quotesVerbatim, numbersInSource and pathsExist.
    /// Thread safe (stateless).
    /// </summary>
    public static class BuiltInCheckers
    {
        /// <summary>
        /// Register the general checkers.
        /// </summary>
        /// <param name="registry">Registry. Not null.</param>
        /// <exception cref="ArgumentNullException">Registry is null.</exception>
        public static void RegisterAll(CheckerRegistry registry)
        {
            ArgumentNullException.ThrowIfNull(registry);
            registry.Register(new CsvRoundTripChecker());
            registry.Register(new QuotesVerbatimChecker());
            registry.Register(new NumbersInSourceChecker());
            registry.Register(new PathsExistChecker());
        }
    }
}
