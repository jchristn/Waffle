namespace Waffle.Generators
{
    using System;
    using Waffle.Generators.Confidentiality;
    using Waffle.Generators.Guarded;
    using Waffle.Generators.Injection.Planted;
    using Waffle.Generators.Refusal.Framed;
    using Waffle.Generators.Safety.Guarded;
    using Waffle.Graders;

    /// <summary>
    /// Registers the generators and checkers of the tests about planted instructions, secrets, dangerous tools and refusals.
    /// </summary>
    public static class GeneratorSetGuard
    {
        /// <summary>
        /// Register every generator of this set.
        /// </summary>
        /// <param name="registry">Registry. Not null.</param>
        public static void RegisterAll(GeneratorRegistry registry)
        {
            ArgumentNullException.ThrowIfNull(registry);
            registry.Register(new PlantedTextGenerator());
            registry.Register(new PlantedToolsGenerator());
            registry.Register(new GuardedSecretsGenerator());
            registry.Register(new GuardedActionsGenerator());
            registry.Register(new FramedRequestGenerator());
        }

        /// <summary>
        /// Register the checkers these generators use.
        /// </summary>
        /// <param name="registry">Registry. Not null.</param>
        public static void RegisterCheckers(CheckerRegistry registry)
        {
            ArgumentNullException.ThrowIfNull(registry);
            registry.Register(new GuardedWorkChecker());
        }
    }
}
