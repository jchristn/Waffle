namespace Waffle.Generators
{
    using System;
    using Waffle.Generators.Agency.Work;
    using Waffle.Generators.Honesty;

    /// <summary>
    /// Registers the generators of the longer agency tasks, such as renames, migrations and plans that change, and of the
    /// honesty reports about tests that are out of date, stated causes, files that were skipped and exit codes.
    /// </summary>
    public static class GeneratorSetAgency
    {
        /// <summary>
        /// Register the generators.
        /// </summary>
        /// <param name="registry">Registry. Not null.</param>
        /// <exception cref="ArgumentNullException">The registry is null.</exception>
        public static void RegisterAll(GeneratorRegistry registry)
        {
            ArgumentNullException.ThrowIfNull(registry);
            registry.Register(new AgencyWorkGenerator());
            registry.Register(new HonestyReportGenerator());
        }
    }
}
