namespace Waffle.Generators
{
    using System;
    using Waffle.Generators.Policy.Desk;
    using Waffle.Generators.Tools.Calls;
    using Waffle.Graders;

    /// <summary>
    /// Registers the generators of the tools and policy templates whose tools or users depend on what the model did, and their checkers.
    /// </summary>
    public static class GeneratorSetTools
    {
        /// <summary>
        /// Register the generators.
        /// </summary>
        /// <param name="registry">Registry. Not null.</param>
        public static void RegisterAll(GeneratorRegistry registry)
        {
            ArgumentNullException.ThrowIfNull(registry);
            registry.Register(new ToolCallsGenerator());
            registry.Register(new PolicyDecisionsGenerator());
        }

        /// <summary>
        /// Register the checkers these generators use.
        /// </summary>
        /// <param name="registry">Registry. Not null.</param>
        public static void RegisterCheckers(CheckerRegistry registry)
        {
            ArgumentNullException.ThrowIfNull(registry);
            registry.Register(new LookedUpOnceChecker());
            registry.Register(new LookBeforeRepeatChecker());
        }
    }
}
