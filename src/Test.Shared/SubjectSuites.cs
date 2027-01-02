namespace Test.Shared
{
    using System.Collections.Generic;
    using Test.Shared.Subjects;
    using Touchstone.Core;

    /// <summary>
    /// Aggregates the subject suites: API providers, command, harness and factory.
    /// </summary>
    public static class SubjectSuites
    {
        /// <summary>
        /// Every suite of this group, with fresh descriptors.
        /// </summary>
        /// <returns>Suites.</returns>
        public static List<TestSuiteDescriptor> All()
        {
            return new List<TestSuiteDescriptor>
            {
                ApiSubjectTests.OpenAi(),
                ApiSubjectTests.Anthropic(),
                ApiSubjectTests.Gemini(),
                CommandSubjectTests.Suite(),
                HarnessSubjectTests.Suite(),
                ToolServerTests.Suite(),
                SubjectFactoryTests.Suite(),
                ModelDiscoveryTests.Suite(),
                OllamaNativeTests.Suite()
            };
        }
    }
}
