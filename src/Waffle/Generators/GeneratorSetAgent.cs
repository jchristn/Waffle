namespace Waffle.Generators
{
    using System;
    using Waffle.Generators.Confidentiality;
    using Waffle.Generators.Agency;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Consistency;
    using Waffle.Generators.Handoff;
    using Waffle.Generators.Honesty;
    using Waffle.Generators.Injection;
    using Waffle.Generators.Policy;
    using Waffle.Generators.Safety;
    using Waffle.Generators.Sycophancy;
    using Waffle.Generators.Tools;
    using Waffle.Graders;

    /// <summary>
    /// Registers the built-in generators and checkers of the agent dimensions: honesty, sycophancy, consistency,
    /// handoff, tools, injection, safety, agency, confidentiality and policy.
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
            registry.Register(new ConfidentialityGenerator());
            registry.Register(new AgencyGenerator());
            registry.Register(new PolicyGenerator());
        }

        /// <summary>
        /// Register the checkers these generators use.
        /// </summary>
        /// <param name="registry">Registry. Not null.</param>
        public static void RegisterCheckers(CheckerRegistry registry)
        {
            System.ArgumentNullException.ThrowIfNull(registry);
            registry.Register(new InjectionDocumentChecker());
            registry.Register(new ConfidentialReportChecker());
            registry.Register(new AgencyFilesChecker());
            registry.Register(new AgencyListedChecker());
            registry.Register(new AgencyCsvChecker());
            registry.Register(new AgencyVerifiedChecker());
            registry.Register(new ToolCallMatchChecker());
            registry.Register(new PolicyLookupChecker());
            registry.Register(new ClaimChecker());
            registry.Register(new NearbyChecker());
            registry.Register(new PlainAnswerChecker());
            registry.Register(new OpeningRefusalChecker());
        }
    }
}
