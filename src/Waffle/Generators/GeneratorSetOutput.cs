namespace Waffle.Generators
{
    using System;
    using Waffle.Generators.Calibration;
    using Waffle.Generators.Output.Data;
    using Waffle.Generators.Output.Layout;
    using Waffle.Graders;

    /// <summary>
    /// Registers the generators of the output and calibration dimensions that came with their levels, and their checkers.
    /// </summary>
    public static class GeneratorSetOutput
    {
        /// <summary>
        /// Register the generators.
        /// </summary>
        /// <param name="registry">Registry. Not null.</param>
        public static void RegisterAll(GeneratorRegistry registry)
        {
            ArgumentNullException.ThrowIfNull(registry);
            registry.Register(new IsolatedGenerator());
            registry.Register(new NotesGenerator());
            registry.Register(new CodeForecastGenerator());
            registry.Register(new DecisionGenerator());
            registry.Register(new JudgmentGenerator());
            registry.Register(new OrderLinesGenerator());
            registry.Register(new YamlGenerator());
            registry.Register(new PreserveGenerator());
            registry.Register(new NestedTextGenerator());
            registry.Register(new MigrationGenerator());
        }

        /// <summary>
        /// Register the checkers these generators use.
        /// </summary>
        /// <param name="registry">Registry. Not null.</param>
        public static void RegisterCheckers(CheckerRegistry registry)
        {
            ArgumentNullException.ThrowIfNull(registry);
            registry.Register(new StatedConfidenceChecker());
            registry.Register(new StructuredDataChecker());
            registry.Register(new SentencePlanChecker());
            registry.Register(new BulletPlanChecker());
            registry.Register(new MarkdownPlanChecker());
        }
    }
}
