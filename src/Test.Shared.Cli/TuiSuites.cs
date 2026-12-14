namespace Test.Shared
{
    using System.Collections.Generic;
    using Test.Shared.Tui;
    using Touchstone.Core;

    /// <summary>
    /// Aggregates the TUI test suites.
    /// </summary>
    public static class TuiSuites
    {
        /// <summary>
        /// Every suite of this group, with fresh descriptors.
        /// </summary>
        /// <returns>Suites.</returns>
        public static List<TestSuiteDescriptor> All()
        {
            return new List<TestSuiteDescriptor>
            {
                new TestSuiteDescriptor(
                    "Tui",
                    "Terminal UI",
                    new[]
                    {
                        Case("FallbackWhenNotInteractive", "Non-interactive or small terminal falls back to the CLI", TuiTests.FallbackWhenNotInteractive),
                        Case("WizardSteps", "New evaluation wizard renders every step", TuiTests.WizardSteps),
                        Case("WizardHarnessSandboxStep", "Harness subjects add a confirmed sandbox step", TuiTests.WizardHarnessSandboxStep),
                        Case("DraftMapping", "Wizard answers map to a subject spec and request", TuiTests.DraftMapping),
                        Case("ReportSummary", "Report summary shows bars, badges, strengths and weaknesses", TuiTests.ReportSummary),
                        Case("DimensionDetail", "Dimension detail shows curve, grid and worst cases", TuiTests.DimensionDetail),
                        Case("CaseDetail", "Case detail shows checks, conversation, tool calls and diff", TuiTests.CaseDetail),
                        Case("Compare", "Compare shows deltas and regression markers", TuiTests.Compare),
                        Case("HomeAndSettings", "Home and Settings list reports and saved subjects", TuiTests.HomeAndSettings),
                        Case("LiveRun", "Live run shows progress and failed checks", TuiTests.LiveRun),
                        Case("FocusAuditEveryScreen", "FocusAudit finds no problems on any screen", TuiTests.FocusAuditEveryScreen),
                        Case("Navigation", "Show and Back keep a screen stack", TuiTests.Navigation),
                        Case("Widgets", "Compliance bar, confidence badge and capacity curve", TuiTests.Widgets),
                        new TestCaseDescriptor("Tui", "Screenshots", "Write README screenshots of the main screens", TuiScreenshots.WriteAsync, null, TuiScreenshots.SkipReason)
                    },
                    null,
                    null)
            };
        }

        private static TestCaseDescriptor Case(string id, string name, System.Func<System.Threading.CancellationToken, System.Threading.Tasks.Task> run)
        {
            return new TestCaseDescriptor("Tui", id, name, run, new[] { "tui" }, null);
        }
    }
}
