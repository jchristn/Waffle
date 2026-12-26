namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Catalog;
    using Waffle.Cli.Arguments;
    using Waffle.Comparison;
    using Waffle.Configuration;
    using Waffle.Judging;
    using Waffle.Cases;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Mcp;
    using Comparison = Waffle.Server.Core.Models.Comparison;

    /// <summary>
    /// The same defaults in the library, the tool, the REST interface, MCP, the dashboard and the documents.
    /// </summary>
    public static class DefaultsTests
    {
        private const string _Suite = "ServerDefaults";

        /// <summary>
        /// Build the suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            string? root = RepoPaths.FindRoot();
            string? skip = root == null ? "repository not found next to the test binary" : null;
            return new TestSuiteDescriptor(_Suite, "Defaults of all surfaces", new List<TestCaseDescriptor>
            {
                ServerSuites.Case(_Suite, "Tolerance", "One tolerance decides whether a comparison is a regression", ct => ToleranceAsync(root!, ct), skip),
                ServerSuites.Case(_Suite, "Selection", "Leaving out the selection runs the same dimensions everywhere", ct => SelectionAsync(root!, ct), skip),
                ServerSuites.Case(_Suite, "Judge", "A stored judge has the limits of the library", ct => JudgeAsync(root!, ct), skip),
                ServerSuites.Case(_Suite, "Depth", "Trials, cases, retries and concurrency are the same", ct => DepthAsync()),
                ServerSuites.Case(_Suite, "Timeout", "A request to a model has the same time everywhere", ct => TimeoutAsync(root!, ct), skip)
            });
        }

        private static string Text(double value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private static string Option(IEnumerable<OptionDefinition> options, string name)
        {
            return options.Single(o => o.Name == name).DefaultText;
        }

        private static async Task<string> InitialAsync(string root, string file, string field, CancellationToken token)
        {
            string text = await File.ReadAllTextAsync(Path.Combine(root, "dashboard", "src", "views", file), token).ConfigureAwait(false);
            // A percent field writes its ratio as percentInput(0.02), every other field a text.
            Match match = Regex.Match(text, "name: '" + field + "'[^\\n]*initial: (?:'([^']*)'|percentInput\\(([0-9.]+)\\))");
            return match.Success ? match.Groups[1].Value + match.Groups[2].Value : throw new InvalidOperationException(file + " has no initial value for " + field + ".");
        }

        private static async Task<string> RowAsync(string root, string file, string start, CancellationToken token)
        {
            string[] lines = await File.ReadAllLinesAsync(Path.Combine(root, "docs", file), token).ConfigureAwait(false);
            return lines.First(l => l.StartsWith(start, StringComparison.Ordinal));
        }

        private static async Task ToleranceAsync(string root, CancellationToken token)
        {
            string expected = Text(ComparisonOptions.DefaultTolerance);
            CoreAssert.Equal("0.02", expected, "the documented value");
            CoreAssert.Equal(expected, Text(new ComparisonOptions().Tolerance), "library");
            CoreAssert.Equal(expected, Text(new Comparison().Tolerance), "stored comparison");
            CoreAssert.Equal(expected, Option(OptionTables.Compare(), "--tolerance"), "tool");
            CoreAssert.Equal(expected, McpToolTable.Find("waffle_compare_runs")!.Parameters.Single(p => p.Name == "tolerance").Default!, "MCP");
            CoreAssert.Equal(expected, await InitialAsync(root, "Compare.tsx", "tolerance", token).ConfigureAwait(false), "dashboard");
            CoreAssert.True((await RowAsync(root, "CLI.md", "| `--tolerance", token).ConfigureAwait(false)).Contains("| " + expected + " |", StringComparison.Ordinal), "docs/CLI.md");
            CoreAssert.True((await File.ReadAllTextAsync(Path.Combine(root, "docs", "contracts", "rest-contracts.md"), token).ConfigureAwait(false)).Contains("Largest drop that is not a regression. Default " + expected + ".", StringComparison.Ordinal), "contract");
        }

        private static async Task SelectionAsync(string root, CancellationToken token)
        {
            CoreAssert.Equal("quick", DimensionCatalog.DefaultSelection, "the documented value");
            CoreAssert.Equal(DimensionCatalog.DefaultSelection, String.Join(",", new EvaluationRequest().Dimensions), "library");
            CoreAssert.Equal(DimensionCatalog.DefaultSelection, Option(OptionTables.Run(), "--dimensions"), "tool");
            foreach (string name in new string[] { "waffle_plan_run", "waffle_start_run" })
                CoreAssert.True(McpToolTable.Find(name)!.Parameters.Single(p => p.Name == "selection").Description.Contains("otherwise " + DimensionCatalog.DefaultSelection + ",", StringComparison.Ordinal), "MCP " + name);
            CoreAssert.True((await File.ReadAllTextAsync(Path.Combine(root, "docs", "contracts", "rest-contracts.md"), token).ConfigureAwait(false)).Contains("Default: the profile's selection, otherwise `" + DimensionCatalog.DefaultSelection + "`", StringComparison.Ordinal), "contract");
        }

        private static async Task JudgeAsync(string root, CancellationToken token)
        {
            JudgeOptions library = new JudgeOptions();
            Judge stored = new Judge();
            CoreAssert.Equal(library.MaxTokens, stored.MaxTokens, "token limit");
            CoreAssert.Equal(library.MaxRetries, stored.MaxRetries, "retries");
            CoreAssert.Equal(Text(library.MaxTokens), await InitialAsync(root, "Judges.tsx", "maxTokens", token).ConfigureAwait(false), "token limit in the dashboard");
            CoreAssert.Equal(Text(library.MaxRetries), await InitialAsync(root, "Judges.tsx", "maxRetries", token).ConfigureAwait(false), "retries in the dashboard");
            // What the server stores, the library must take.
            foreach (int retries in new int[] { 0, 20 }) library.MaxRetries = new Judge { MaxRetries = retries }.MaxRetries;
            foreach (double kappa in new double[] { -1, 1 }) library.Kappa = new Judge { Kappa = kappa }.Kappa;
        }

        private static Task DepthAsync()
        {
            EvaluationRequest library = new EvaluationRequest();
            List<OptionDefinition> tool = OptionTables.Run();
            foreach (string name in new string[] { "concurrency", "maxRetries" })
                CoreAssert.Equal(RunSettingCatalog.Find(name)!.DefaultText!, Option(tool, name == "concurrency" ? "--concurrency" : "--max-retries"), name);
            CoreAssert.Equal(Text(library.Concurrency), Option(tool, "--concurrency"), "concurrency of a request");
            string depth = Option(tool, "--depth");
            CoreAssert.Equal(RunSettingCatalog.Find("trials")!.DefaultText!, Text(CaseTargets.TrialsForDepth(depth)), "trials");
            CoreAssert.Equal(RunSettingCatalog.Find("minCases")!.DefaultText!, Text(CaseTargets.ForDepth(depth).MinPerDimension), "cases");
            return Task.CompletedTask;
        }

        private static async Task TimeoutAsync(string root, CancellationToken token)
        {
            string expected = Option(OptionTables.Subject(), "--timeout");
            CoreAssert.Equal(expected, Text(new Subject().TimeoutSeconds), "stored subject");
            string text = await File.ReadAllTextAsync(Path.Combine(root, "dashboard", "src", "views", "subjectFields.ts"), token).ConfigureAwait(false);
            CoreAssert.True(Regex.IsMatch(text, "name: 'timeoutSeconds'[^\\n]*initial: '" + expected + "'"), "dashboard");
        }
    }
}
