namespace Waffle.Generators
{
    using System;
    using Waffle.Generators.Code.Async;
    using Waffle.Generators.Code.Logs;
    using Waffle.Generators.Code.Security;
    using Waffle.Generators.Code.Sql;
    using Waffle.Generators.Code.Tests;
    using Waffle.Generators.Code.Types;
    using Waffle.Generators.Review.Fix;
    using Waffle.Graders;

    /// <summary>
    /// Registers the generators and checkers for queries, security, tests, types, asynchronous code, logs and repairs of a
    /// reviewed change.
    /// </summary>
    public static class GeneratorSetCoding
    {
        /// <summary>
        /// Register the generators.
        /// </summary>
        /// <param name="registry">Registry. Not null.</param>
        public static void RegisterAll(GeneratorRegistry registry)
        {
            ArgumentNullException.ThrowIfNull(registry);
            registry.Register(new SqlGenerator());
            registry.Register(new SecurityGenerator());
            registry.Register(new SecurityFixGenerator());
            registry.Register(new TestWritingGenerator());
            registry.Register(new AsyncOrderGenerator());
            registry.Register(new TypesGenerator());
            registry.Register(new LogsGenerator());
            registry.Register(new ReviewFixGenerator());
        }

        /// <summary>
        /// Register the checkers these generators use.
        /// </summary>
        /// <param name="registry">Registry. Not null.</param>
        public static void RegisterCheckers(CheckerRegistry registry)
        {
            ArgumentNullException.ThrowIfNull(registry);
            registry.Register(new SqlQueryChecker());
            registry.Register(new RowsAnswerChecker());
            registry.Register(new MutantTestsChecker());
            registry.Register(new PatchTestsChecker());
        }
    }
}
