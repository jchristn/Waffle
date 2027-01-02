namespace Waffle.Generators
{
    using System;
    using Waffle.Generators.Calibration;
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
        }

        /// <summary>
        /// Register the checkers these generators use.
        /// </summary>
        /// <param name="registry">Registry. Not null.</param>
        public static void RegisterCheckers(CheckerRegistry registry)
        {
            ArgumentNullException.ThrowIfNull(registry);
            registry.Register(new StatedConfidenceChecker());
        }
    }
}
