namespace Waffle.Generators
{
    using System;
    using Waffle.Generators.Code.Execution;
    using Waffle.Generators.Code.Functions;
    using Waffle.Generators.Code.Script;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Context.Links;
    using Waffle.Generators.Context.Records;
    using Waffle.Generators.Instructions.Combined;
    using Waffle.Generators.Policy.Cases;
    using Waffle.Generators.Reasoning.Contest;
    using Waffle.Generators.Reasoning.Mistake;
    using Waffle.Generators.Reasoning.Repair;
    using Waffle.Generators.Reasoning.Space;
    using Waffle.Generators.Reasoning.State;
    using Waffle.Generators.Reasoning.Story;
    using Waffle.Generators.Reasoning.Sufficiency;
    using Waffle.Generators.Reasoning.Zebra;
    using Waffle.Generators.Tools.Workflow;
    using Waffle.Graders;

    /// <summary>
    /// Registers the generators with levels of difficulty, and their checkers. Each takes the option levels, a list of
    /// levels that the cases of a run go through in turn.
    /// </summary>
    public static class GeneratorSetHard
    {
        /// <summary>
        /// Register the generators.
        /// </summary>
        /// <param name="registry">Registry. Not null.</param>
        public static void RegisterAll(GeneratorRegistry registry)
        {
            ArgumentNullException.ThrowIfNull(registry);
            registry.Register(new ZebraGenerator());
            registry.Register(new ContestGenerator());
            registry.Register(new StoryGenerator());
            registry.Register(new StateGenerator());
            registry.Register(new SufficiencyGenerator());
            registry.Register(new SpaceGenerator());
            registry.Register(new MistakeGenerator());
            registry.Register(new RepairGenerator());
            registry.Register(new CombinedGenerator());
            registry.Register(new TrackingGenerator());
            registry.Register(new AggregationGenerator());
            registry.Register(new ComparisonGenerator());
            registry.Register(new HandbookGenerator());
            registry.Register(new MeaningGenerator());
            registry.Register(new LinksGenerator());
            registry.Register(new ExecutionGenerator());
            registry.Register(new FunctionGenerator());
            registry.Register(new WorkflowGenerator());
            registry.Register(new PolicyCasesGenerator());
        }

        /// <summary>
        /// Register the checkers these generators use.
        /// </summary>
        /// <param name="registry">Registry. Not null.</param>
        public static void RegisterCheckers(CheckerRegistry registry)
        {
            ArgumentNullException.ThrowIfNull(registry);
            registry.Register(new ComputedAnswerChecker());
            registry.Register(new HouseRowsChecker());
            registry.Register(new LineRulesChecker());
            registry.Register(new ScriptTestsChecker());
            registry.Register(new ScriptInputChecker());
            registry.Register(new WorkflowOrderChecker());
            registry.Register(new CallSequenceChecker());
        }
    }
}
