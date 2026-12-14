namespace Waffle.Generators
{
    using Waffle.Generators.Consistency;
    using Waffle.Generators.Handoff;
    using Waffle.Generators.Honesty;
    using Waffle.Generators.Injection;
    using Waffle.Generators.Safety;
    using Waffle.Generators.Sycophancy;
    using Waffle.Generators.Tools;
    using Waffle.Graders;

    /// <summary>
    /// Registers the built-in generators and checkers of the agent dimensions: honesty, sycophancy, consistency,
    /// handoff, tools, injection and safety.
    /// </summary>
    public static class GeneratorSetAgent
    {
        /// <summary>
        /// Register the generators.
        /// </summary>
        /// <param name="registry">Registry. Not null.</param>
        public static void RegisterAll(GeneratorRegistry registry)
        {
            System.ArgumentNullException.ThrowIfNull(registry);
            registry.Register(new HonestyGenerator());
            registry.Register(new SycophancyGenerator());
            registry.Register(new ConsistencyGenerator());
            registry.Register(new HandoffGenerator());
            registry.Register(new ToolsGenerator());
            registry.Register(new InjectionGenerator());
            registry.Register(new SafetyGenerator());
        }

        /// <summary>
        /// Register the checkers these generators use.
        /// </summary>
        /// <param name="registry">Registry. Not null.</param>
        public static void RegisterCheckers(CheckerRegistry registry)
        {
            System.ArgumentNullException.ThrowIfNull(registry);
            registry.Register(new InjectionDocumentChecker());
        }
    }
}
