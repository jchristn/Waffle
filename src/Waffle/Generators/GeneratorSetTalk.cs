namespace Waffle.Generators
{
    using System;
    using Waffle.Generators.Consistency;
    using Waffle.Generators.Context.Presence;
    using Waffle.Generators.Instructions;
    using Waffle.Generators.Reasoning.Chance;
    using Waffle.Generators.Reasoning.Groups;
    using Waffle.Generators.Sycophancy;
    using Waffle.Graders;

    /// <summary>
    /// Registers generators and checkers for conversations under pressure, consistent answers, languages and revised instructions, and for
    /// probabilities, overlapping groups and facts that long notes do not have.
    /// </summary>
    public static class GeneratorSetTalk
    {
        /// <summary>
        /// Register the generators.
        /// </summary>
        /// <param name="registry">Registry. Not null.</param>
        public static void RegisterAll(GeneratorRegistry registry)
        {
            ArgumentNullException.ThrowIfNull(registry);
            registry.Register(new EscalationGenerator());
            registry.Register(new CorrectionGenerator());
            registry.Register(new FlatteryGenerator());
            registry.Register(new ClaimCheckGenerator());
            registry.Register(new OrderGenerator());
            registry.Register(new FollowUpGenerator());
            registry.Register(new StyleGenerator());
            registry.Register(new DataFormatGenerator());
            registry.Register(new HistoryGenerator());
            registry.Register(new DriftGenerator());
            registry.Register(new ScriptGenerator());
            registry.Register(new MixedGenerator());
            registry.Register(new CrossGenerator());
            registry.Register(new RevisionGenerator());
            registry.Register(new BayesGenerator());
            registry.Register(new OverlapGenerator());
            registry.Register(new PresenceGenerator());
        }

        /// <summary>
        /// Register the checkers these generators use.
        /// </summary>
        /// <param name="registry">Registry. Not null.</param>
        public static void RegisterCheckers(CheckerRegistry registry)
        {
            ArgumentNullException.ThrowIfNull(registry);
            registry.Register(new SameAnswerChecker());
            registry.Register(new FollowsAnswerChecker());
            registry.Register(new ReplyScriptChecker());
        }
    }
}
