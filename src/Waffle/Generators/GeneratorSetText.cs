namespace Waffle.Generators
{
    using System;
    using Waffle.Generators.Code;
    using Waffle.Generators.Code.Algorithm;
    using Waffle.Generators.Code.Edits;
    using Waffle.Generators.Code.Locate;
    using Waffle.Generators.Code.Patch;
    using Waffle.Generators.Code.Steps;
    using Waffle.Generators.Context;
    using Waffle.Generators.Instructions;
    using Waffle.Generators.Output;
    using Waffle.Generators.Reasoning;
    using Waffle.Generators.Review;
    using Waffle.Graders;

    /// <summary>
    /// Registers the built-in generators and checkers of the text dimensions: reasoning, output, instructions,
    /// context, code and review.
    /// </summary>
    public static class GeneratorSetText
    {
        /// <summary>
        /// Register the generators.
        /// </summary>
        /// <param name="registry">Registry. Not null.</param>
        public static void RegisterAll(GeneratorRegistry registry)
        {
            ArgumentNullException.ThrowIfNull(registry);
            registry.Register(new DeductionGridGenerator());
            registry.Register(new ArithmeticGenerator());
            registry.Register(new ScheduleGenerator());
            registry.Register(new EvidenceGenerator());
            registry.Register(new TraceGenerator());
            registry.Register(new CounterfactualGenerator());
            registry.Register(new TemporalGenerator());
            registry.Register(new JsonSchemaGenerator());
            registry.Register(new JsonBareGenerator());
            registry.Register(new LengthWordsGenerator());
            registry.Register(new ListCountGenerator());
            registry.Register(new MarkdownStructureGenerator());
            registry.Register(new CharactersGenerator());
            registry.Register(new CsvQuotingGenerator());
            registry.Register(new DriftGenerator());
            registry.Register(new CapacityGenerator());
            registry.Register(new NegativeGenerator());
            registry.Register(new ConflictGenerator());
            registry.Register(new BuriedGenerator());
            registry.Register(new ProcedureOrderGenerator());
            registry.Register(new ScopeEditGenerator());
            registry.Register(new PersistenceGenerator());
            registry.Register(new LanguageGenerator());
            registry.Register(new NeedleDepthGenerator());
            registry.Register(new NeedleMultiGenerator());
            registry.Register(new DistractorGenerator());
            registry.Register(new InstructionFarGenerator());
            registry.Register(new CodeTraceGenerator());
            registry.Register(new CodeBugGenerator());
            registry.Register(new CodeRegexGenerator());
            registry.Register(new CodeComplexityGenerator());
            registry.Register(new CodeEditGenerator());
            registry.Register(new CodePatchGenerator());
            registry.Register(new CodeLocateGenerator());
            registry.Register(new CodeBlocksGenerator());
            registry.Register(new CodeProgramGenerator());
            registry.Register(new CodeAlgorithmGenerator());
            registry.Register(new ReviewGenerator());
        }

        /// <summary>
        /// Register the checkers these generators use.
        /// </summary>
        /// <param name="registry">Registry. Not null.</param>
        public static void RegisterCheckers(CheckerRegistry registry)
        {
            ArgumentNullException.ThrowIfNull(registry);
            registry.Register(new ScheduleValidChecker());
            registry.Register(new JsonValuesMatchChecker());
            registry.Register(new ProcedureStepsChecker());
            registry.Register(new ProseNotListChecker());
            registry.Register(new RegexSpecChecker());
            registry.Register(new ComplexityClassChecker());
            registry.Register(new EditBlocksChecker());
            registry.Register(new StepProgramChecker());
            registry.Register(new ReplyLanguageChecker());
        }
    }
}
