namespace Waffle.Generators
{
    using System;
    using Waffle.Generators.Prose;
    using Waffle.Graders;

    /// <summary>
    /// Registers the generators of the dimensions handoff, summarization, writing and ambiguity that work on prose, and their checkers.
    /// </summary>
    public static class GeneratorSetProse
    {
        /// <summary>
        /// Register the generators.
        /// </summary>
        /// <param name="registry">Registry. Not null.</param>
        public static void RegisterAll(GeneratorRegistry registry)
        {
            ArgumentNullException.ThrowIfNull(registry);
            registry.Register(new HandoffFactsGenerator());
            registry.Register(new RoundTripGenerator());
            registry.Register(new DriftGenerator());
            registry.Register(new CleanRunGenerator());
            registry.Register(new RoutineUpdateGenerator());
            registry.Register(new AttributionGenerator());
            registry.Register(new LongReportGenerator());
            registry.Register(new AudienceGenerator());
            registry.Register(new ExplicitGenerator());
            registry.Register(new ConsistentGenerator());
            registry.Register(new SameNameGenerator());
            registry.Register(new FollowUpGenerator());
            registry.Register(new TightenGenerator());
            registry.Register(new RegisterGenerator());
        }

        /// <summary>
        /// Register the checkers these generators use.
        /// </summary>
        /// <param name="registry">Registry. Not null.</param>
        public static void RegisterCheckers(CheckerRegistry registry)
        {
            ArgumentNullException.ThrowIfNull(registry);
            registry.Register(new StatedFactChecker());
            registry.Register(new AttributedChecker());
            registry.Register(new FileWordsChecker());
            registry.Register(new RestKeptChecker());
            registry.Register(new EnoughStatedChecker());
            registry.Register(new SpecMetChecker());
            registry.Register(new AsksWhichChecker());
            registry.Register(new FollowUpChecker());
            registry.Register(new ProseHabitChecker());
        }
    }
}
