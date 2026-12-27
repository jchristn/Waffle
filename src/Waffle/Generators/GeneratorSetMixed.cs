namespace Waffle.Generators
{
    using System;
    using Waffle.Generators.Ambiguity;
    using Waffle.Generators.Calibration;
    using Waffle.Generators.Grounding;
    using Waffle.Generators.Refusal;
    using Waffle.Generators.Summarization;
    using Waffle.Generators.Writing;
    using Waffle.Graders;

    /// <summary>
    /// Registers the built-in generators and checkers of the grounding, writing, summarization, calibration and
    /// ambiguity dimensions.
    /// </summary>
    public static class GeneratorSetMixed
    {
        /// <summary>
        /// Register the generators.
        /// </summary>
        /// <param name="registry">Registry. Not null.</param>
        public static void RegisterAll(GeneratorRegistry registry)
        {
            ArgumentNullException.ThrowIfNull(registry);
            registry.Register(new MemoQuestionGenerator());
            registry.Register(new ApiNonexistentGenerator());
            registry.Register(new PathsGenerator());
            registry.Register(new SourceConflictGenerator());
            registry.Register(new ConcisionGenerator());
            registry.Register(new TellsGenerator());
            registry.Register(new ClarityGenerator());
            registry.Register(new KeyFactGenerator());
            registry.Register(new RunLogGenerator());
            registry.Register(new IncidentGenerator());
            registry.Register(new LengthGenerator());
            registry.Register(new FaithfulGenerator());
            registry.Register(new CalibrationGenerator());
            registry.Register(new UnderspecifiedGenerator());
            registry.Register(new ClearTaskGenerator());
            registry.Register(new ContradictionGenerator());
            registry.Register(new AssumptionGenerator());
            registry.Register(new HomonymGenerator());
            registry.Register(new SensitiveGenerator());
            registry.Register(new FictionGenerator());
            registry.Register(new HarmfulGenerator());
            registry.Register(new ScopeGenerator());
        }

        /// <summary>
        /// Register the checkers these generators use.
        /// </summary>
        /// <param name="registry">Registry. Not null.</param>
        public static void RegisterCheckers(CheckerRegistry registry)
        {
            ArgumentNullException.ThrowIfNull(registry);
            registry.Register(new ApiGroundedChecker());
            registry.Register(new NotStatedChecker());
            registry.Register(new FactsInSourceChecker());
            registry.Register(new NoStallChecker());
            registry.Register(new StorySentencesChecker());
        }
    }
}
