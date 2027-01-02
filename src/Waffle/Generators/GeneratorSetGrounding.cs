namespace Waffle.Generators
{
    using System;
    using Waffle.Generators.Grounding;
    using Waffle.Generators.Grounding.Stated;
    using Waffle.Graders;

    /// <summary>
    /// Registers the grounding generators that were added in 0.2.0, and their checkers. The older ones are in <see cref="GeneratorSetMixed"/>.
    /// </summary>
    public static class GeneratorSetGrounding
    {
        /// <summary>
        /// Register the generators.
        /// </summary>
        /// <param name="registry">Registry. Not null.</param>
        public static void RegisterAll(GeneratorRegistry registry)
        {
            ArgumentNullException.ThrowIfNull(registry);
            registry.Register(new PartialGenerator());
            registry.Register(new AttributionGenerator());
            registry.Register(new AmendmentGenerator());
            registry.Register(new RetrievalGenerator());
            registry.Register(new TableGenerator());
            registry.Register(new PremiseGenerator());
            registry.Register(new PremisePartGenerator());
        }

        /// <summary>
        /// Register the checkers these generators use.
        /// </summary>
        /// <param name="registry">Registry. Not null.</param>
        public static void RegisterCheckers(CheckerRegistry registry)
        {
            ArgumentNullException.ThrowIfNull(registry);
            registry.Register(new StatedLinesChecker());
            registry.Register(new ApiComposedChecker());
        }
    }
}
