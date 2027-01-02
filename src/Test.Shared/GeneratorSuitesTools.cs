namespace Test.Shared
{
    using System.Collections.Generic;
    using Test.Shared.GeneratorsTools;
    using Touchstone.Core;

    /// <summary>
    /// Aggregates the suites for tools whose answers depend on the calls before, for users who react to the model, and for the templates of
    /// tools and policy that use them.
    /// </summary>
    public static class GeneratorSuitesTools
    {
        /// <summary>
        /// Every suite of this group, with fresh descriptors.
        /// </summary>
        /// <returns>Suites.</returns>
        public static List<TestSuiteDescriptor> All()
        {
            return new List<TestSuiteDescriptor>
            {
                SimulatedStateTests.Suite(),
                ReactiveUserTests.Suite(),
                ToolCallTests.Suite(),
                ReactionTests.Suite()
            };
        }
    }
}
