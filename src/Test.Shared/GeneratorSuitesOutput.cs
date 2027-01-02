namespace Test.Shared
{
    using System.Collections.Generic;
    using Test.Shared.GeneratorsOutput;
    using Touchstone.Core;

    /// <summary>
    /// Aggregates the suites for the output and calibration templates with levels, their checkers and their scoring.
    /// </summary>
    public static class GeneratorSuitesOutput
    {
        /// <summary>
        /// Every suite of this group, with fresh descriptors.
        /// </summary>
        /// <returns>Suites.</returns>
        public static List<TestSuiteDescriptor> All()
        {
            return new List<TestSuiteDescriptor>
            {
                CalibrationSkillTests.Suite(),
                CalibrationLevelTests.Suite(),
                OutputReplyTests.Suite(),
                OutputLevelTests.Suite()
            };
        }
    }
}
