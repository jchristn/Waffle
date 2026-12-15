namespace Test.Shared.Cli
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Catalog;
    using Waffle.Cli.Arguments;
    using Waffle.Cli.Commands;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// Cli.Arguments: parsing, validation and mapping of command line options.
    /// </summary>
    public static class CliArgumentsTests
    {
        private const string _Suite = "Cli-Arguments";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Cli.Arguments", new List<TestCaseDescriptor>
            {
                Case("MissingModel", "Missing --model exits 2 with usage", async ct =>
                {
                    CliRunResult r = await CliHarness.RunAsync(new[] { "run" }, null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 2);
                    CliHarness.Assert(r.Stderr.Contains("--model is required") && r.Stderr.Contains("Usage: waffle run"), "Expected the error and usage on stderr.");
                    CliHarness.Assert(r.Stdout.Length == 0, "Nothing should go to stdout.");
                }),
                Case("UnknownDimension", "Unknown dimension exits 2 and lists valid ones", async ct =>
                {
                    CliRunResult r = await CliHarness.RunAsync(new[] { "run", "--model", "m", "--dimensions", "quick,bogus" }, null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 2);
                    CliHarness.Assert(r.Stderr.Contains("bogus") && r.Stderr.Contains("Valid dimensions") && r.Stderr.Contains("instructions") && r.Stderr.Contains("integrity"), "Expected valid names listed.");
                }),
                Case("FullExpandsToSixteen", "full expands to sixteen dimensions", ct =>
                {
                    Selection sel = Select("full");
                    CliHarness.Assert(sel.Dimensions.Count == 16, "Expected 16 dimensions, got " + sel.Dimensions.Count + ".");
                    return Task.CompletedTask;
                }),
                Case("FullMinusWriting", "full,-writing excludes writing", ct =>
                {
                    Selection sel = Select("full,-writing");
                    CliHarness.Assert(sel.Dimensions.Count == 15 && !sel.Dimensions.Contains("writing"), "Expected writing excluded.");
                    return Task.CompletedTask;
                }),
                Case("SubDimensionSelection", "Sub-dimension selection selects only that sub-dimension", ct =>
                {
                    Selection sel = Select("instructions.capacity");
                    CliHarness.Assert(sel.Dimensions.Count == 1 && sel.Dimensions[0] == "instructions", "Expected instructions only.");
                    CliHarness.Assert(sel.Templates.Count == 1 && sel.Templates[0] == "instructions.capacity.t", "Expected one template.");
                    CliHarness.Assert(sel.SubDimensions.Contains("instructions.capacity"), "Expected the named sub-dimension recorded.");
                    return Task.CompletedTask;
                }),
                Case("PrevalidateAcceptsSubDimension", "Selection prevalidation accepts presets, dimensions and dotted ids", ct =>
                {
                    RunOptionsMapper.PrevalidateDimensions(new List<string> { "full,-writing,honesty.reporting,agent" });
                    return Task.CompletedTask;
                }),
                Case("HarnessWithoutHarness", "--access harness without --harness exits 2", async ct =>
                {
                    CliRunResult r = await CliHarness.RunAsync(new[] { "run", "--model", "m", "--access", "harness", "--yes" }, null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 2);
                    CliHarness.Assert(r.Stderr.Contains("--harness"), "Expected a message naming --harness.");
                }),
                Case("CommandWithoutCommand", "--access command without --command exits 2", async ct =>
                {
                    CliRunResult r = await CliHarness.RunAsync(new[] { "run", "--model", "m", "--access", "command" }, null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 2);
                }),
                Case("ConflictingKeys", "Conflicting --api-key and --api-key-env exits 2", async ct =>
                {
                    CliRunResult r = await CliHarness.RunAsync(new[] { "run", "--model", "m", "--api-key", "sk-secret-123", "--api-key-env", "KEY" }, null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 2);
                    CliHarness.Assert(r.Stderr.Contains("--api-key-env"), "Expected the conflict named.");
                    CliHarness.Assert(!r.Stderr.Contains("sk-secret-123"), "The key must not be echoed.");
                }),
                Case("NumericRanges", "Every bounded numeric option rejects out-of-range values and accepts its bounds", ct =>
                {
                    int checkedCount = 0;
                    List<List<OptionDefinition>> tables = new List<List<OptionDefinition>> { OptionTables.Run(), OptionTables.Compare(), OptionTables.JudgeCalibrate() };
                    foreach (List<OptionDefinition> table in tables)
                    {
                        foreach (OptionDefinition o in table.Where(x => x.Kind != OptionKindEnum.Flag && x.Kind != OptionKindEnum.String))
                        {
                            if (o.Min != null && o.Min.Value > Int32.MinValue)
                            {
                                ExpectReject(table, o, Below(o));
                                ExpectAccept(table, o, Num(o.Min.Value, o.Kind));
                                checkedCount++;
                            }
                            if (o.Max != null && o.Max.Value < Int32.MaxValue)
                            {
                                ExpectReject(table, o, Above(o));
                                ExpectAccept(table, o, Num(o.Max.Value, o.Kind));
                                checkedCount++;
                            }
                            ExpectReject(table, o, "abc");
                        }
                    }
                    CliHarness.Assert(checkedCount >= 20, "Expected many bounded options, checked " + checkedCount + ".");
                    return Task.CompletedTask;
                }),
                Case("RangeExitCode", "An out-of-range --trials exits 2 from the CLI", async ct =>
                {
                    CliRunResult r = await CliHarness.RunAsync(new[] { "run", "--model", "m", "--trials", "51" }, null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 2);
                    CliHarness.Assert(r.Stderr.Contains("at most 50"), "Expected the bound in the message.");
                }),
                Case("DepthMapping", "--depth sets the case targets and trials", ct =>
                {
                    CheckDepth("quick", 40, 0, 1);
                    CheckDepth("standard", 60, 0, 3);
                    CheckDepth("thorough", 120, 30, 5);
                    EvaluationRequest def = RunOptionsMapper.ToRequest(RunOptionsMapper.ParseRun(new[] { "--model", "m" }), null);
                    CliHarness.Assert(def.Variants == null && def.Targets.MinPerDimension == 60 && def.Trials == 3, "Default depth must be standard.");
                    return Task.CompletedTask;
                }),
                Case("TrialsOverrideDepth", "Explicit --trials, --cases, --sub-cases and --variants override depth", ct =>
                {
                    EvaluationRequest r = RunOptionsMapper.ToRequest(RunOptionsMapper.ParseRun(new[] { "--model", "m", "--depth", "thorough", "--trials", "2" }), null);
                    CliHarness.Assert(r.Trials == 2 && r.Variants == null && r.Targets.MinPerDimension == 120, "Expected trials 2 and the thorough targets.");
                    r = RunOptionsMapper.ToRequest(RunOptionsMapper.ParseRun(new[] { "--model", "m", "--depth", "quick", "--variants", "7" }), null);
                    CliHarness.Assert(r.Trials == 1 && r.Variants == 7, "Expected trials 1 and variants 7.");
                    r = RunOptionsMapper.ToRequest(RunOptionsMapper.ParseRun(new[] { "--model", "m", "--cases", "90", "--sub-cases", "12" }), null);
                    CliHarness.Assert(r.Variants == null && r.Targets.MinPerDimension == 90 && r.Targets.MinPerSubDimension == 12 && r.Trials == 3, "Expected 90 per dimension and 12 per sub-dimension.");
                    bool refused = false;
                    try { RunOptionsMapper.ToRequest(RunOptionsMapper.ParseRun(new[] { "--model", "m", "--variants", "3", "--cases", "90" }), null); }
                    catch (CliUsageException) { refused = true; }
                    CliHarness.Assert(refused, "--variants with --cases must be a usage error.");
                    return Task.CompletedTask;
                }),
                Case("RequestMapping", "Run options map onto the evaluation request", ct =>
                {
                    ParsedArguments a = RunOptionsMapper.ParseRun(new[] { "--model", "m", "--dimensions", "quick", "--dimensions", "honesty", "--seed", "42", "--temperature", "0.5",
                        "--concurrency", "8", "--transcripts", "all", "--tools", "off", "--max-error-rate", "0.1", "--price-input", "1.5", "--max-cost-usd", "3", "--redact-endpoint", "--label", "x" });
                    EvaluationRequest r = RunOptionsMapper.ToRequest(a, null);
                    CliHarness.Assert(r.Dimensions.Count == 2 && r.Seed == 42 && r.Sampling.Temperature == 0.5 && r.Concurrency == 8, "Basic mapping failed.");
                    CliHarness.Assert(r.Transcripts == TranscriptRetentionEnum.All && r.ToolMode == ToolModeEnum.Off && r.MaxErrorRate == 0.1, "Enum mapping failed.");
                    CliHarness.Assert(r.Pricing.InputPerMillionTokens == 1.5m && r.MaxCostUsd == 3m && r.RedactEndpoint && r.Label == "x", "Budget mapping failed.");
                    SubjectSpec spec = RunOptionsMapper.ToSubjectSpec(a, null, n => null);
                    CliHarness.Assert(!spec.EnableTools && spec.Model == "m", "Spec mapping failed.");
                    return Task.CompletedTask;
                }),
                Case("CostNeedsPrices", "--max-cost-usd without prices exits 2", async ct =>
                {
                    CliRunResult r = await CliHarness.RunAsync(new[] { "run", "--model", "m", "--max-cost-usd", "5" }, null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 2);
                }),
                Case("FailUnderParsing", "--fail-under parses pairs and rejects malformed values", async ct =>
                {
                    Dictionary<string, double> t = RunOptionsMapper.ParseFailUnder(new List<string> { "output=0.8,instructions=0.75", "overall=0.5" });
                    CliHarness.Assert(t.Count == 3 && t["instructions"] == 0.75, "Parsing failed.");
                    CliRunResult r = await CliHarness.RunAsync(new[] { "run", "--model", "m", "--fail-under", "output=high" }, null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 2);
                }),
                Case("UnknownCommand", "Unknown command exits 2", async ct =>
                {
                    CliRunResult r = await CliHarness.RunAsync(new[] { "frobnicate" }, null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 2);
                    CliHarness.Assert(r.Stderr.Contains("Unknown command") && r.Stderr.Contains("waffle --help") && !r.Stderr.Contains("Options:"), "Expected a short error with a pointer to --help.");
                }),
                Case("UnknownOption", "Unknown option exits 2", async ct =>
                {
                    CliRunResult r = await CliHarness.RunAsync(new[] { "run", "--model", "m", "--bogus" }, null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 2);
                    CliHarness.Assert(r.Stderr.Contains("--bogus"), "Expected the option named.");
                }),
                Case("BadChoice", "A value outside an option's choices exits 2", async ct =>
                {
                    CliRunResult r = await CliHarness.RunAsync(new[] { "run", "--model", "m", "--provider", "openia" }, null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 2);
                    CliHarness.Assert(r.Stderr.Contains("anthropic"), "Expected the choices listed.");
                }),
                Case("RepeatedSingleOption", "A non-repeatable option given twice exits 2", async ct =>
                {
                    CliRunResult r = await CliHarness.RunAsync(new[] { "run", "--model", "m", "--model", "n" }, null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 2);
                }),
                Case("HarnessNeedsYes", "Non-interactive harness run without --yes exits 2 naming the sandbox root", async ct =>
                {
                    CliRunResult r = await CliHarness.RunAsync(new[] { "run", "--model", "m", "--access", "harness", "--harness", "codex" }, null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 2);
                    CliHarness.Assert(r.Stderr.Contains("--yes") && r.Stderr.Contains("sandboxes under"), "Expected the confirmation message.");
                }),
                Case("CommandLineRedaction", "Recorded command lines hide secrets", ct =>
                {
                    string line = CommandLineRedactor.Build(new List<string> { "run", "--model", "m", "--api-key", "sk-abc", "--header", "X-Token: tok-9", "--header=Y: v2" }, OptionTables.Run(), new List<string> { "tok-9" });
                    CliHarness.Assert(!line.Contains("sk-abc") && !line.Contains("tok-9") && !line.Contains("v2"), "Secrets leaked: " + line);
                    CliHarness.Assert(line.Contains("--api-key ***") && line.Contains("X-Token: ***"), "Expected *** placeholders: " + line);
                    return Task.CompletedTask;
                }),
                Case("HelpExitsZero", "--help prints usage to stdout and exits 0", async ct =>
                {
                    CliRunResult r = await CliHarness.RunAsync(new[] { "run", "--help" }, null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 0);
                    CliHarness.Assert(r.Stdout.Contains("--fail-under") && r.Stdout.Contains("--max-tool-iterations"), "Expected the run options.");
                })
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> body)
        {
            return new TestCaseDescriptor(_Suite, id, name, body, new[] { "fast", "cli" }, null);
        }

        private static Selection Select(string selection)
        {
            List<string> templates = new List<string>();
            Dictionary<string, string> dim = new Dictionary<string, string>(StringComparer.Ordinal);
            Dictionary<string, string> sub = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (Dimension d in DimensionCatalog.Dimensions)
            {
                foreach (string s in new[] { "capacity", "other" })
                {
                    string t = d.Id + "." + s + ".t";
                    templates.Add(t);
                    dim[t] = d.Id;
                    sub[t] = d.Id + "." + s;
                }
            }
            return SelectionParser.Parse(new List<string> { selection }, templates, dim, sub);
        }

        private static void CheckDepth(string depth, int perDimension, int perSubDimension, int trials)
        {
            EvaluationRequest r = RunOptionsMapper.ToRequest(RunOptionsMapper.ParseRun(new[] { "--model", "m", "--depth", depth }), null);
            CliHarness.Assert(r.Variants == null && r.Targets.MinPerDimension == perDimension && r.Targets.MinPerSubDimension == perSubDimension && r.Trials == trials,
                "Depth " + depth + " should give " + perDimension + " cases per dimension, " + perSubDimension + " per sub-dimension and " + trials + " trials.");
        }

        private static string Below(OptionDefinition o)
        {
            return o.Kind == OptionKindEnum.Int || o.Kind == OptionKindEnum.Long ? Num(o.Min!.Value - 1, o.Kind) : Num(o.Min!.Value - 0.01, o.Kind);
        }

        private static string Above(OptionDefinition o)
        {
            return o.Kind == OptionKindEnum.Int || o.Kind == OptionKindEnum.Long ? Num(o.Max!.Value + 1, o.Kind) : Num(o.Max!.Value + 0.01, o.Kind);
        }

        private static string Num(double v, OptionKindEnum kind)
        {
            if (kind == OptionKindEnum.Int || kind == OptionKindEnum.Long) return ((long)v).ToString(CultureInfo.InvariantCulture);
            return v.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static void ExpectReject(List<OptionDefinition> table, OptionDefinition o, string value)
        {
            try
            {
                ArgumentParser.Parse(new[] { o.Name, value }, table);
            }
            catch (CliUsageException)
            {
                return;
            }
            throw new InvalidOperationException(o.Name + " accepted out-of-range or invalid value " + value + ".");
        }

        private static void ExpectAccept(List<OptionDefinition> table, OptionDefinition o, string value)
        {
            try
            {
                ArgumentParser.Parse(new[] { o.Name, value }, table);
            }
            catch (CliUsageException e)
            {
                throw new InvalidOperationException(o.Name + " rejected boundary value " + value + ": " + e.Message);
            }
        }
    }
}
