namespace Test.Shared.Docs
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Catalog;
    using Waffle.Suites;

    /// <summary>
    /// The documents agree with the repository: links, files, commands and options.
    /// </summary>
    public static class DocumentTests
    {
        private const string _Suite = "Documents";
        private static readonly string[] _SkippedFolders = new string[] { "node_modules", "bin", "obj", "out", "packs", "dist", ".git", ".claude", "test-results", "playwright-report" };
        // They tell what was true or wanted at a date, so their commands are not compared with today's.
        private static readonly string[] _History = new string[] { "archive/", "user-testing/", "V020_PLAN.md", "DIMENSIONS_PLAN.md", "CHANGELOG.md" };

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            string? root = RepoPaths.FindRoot();
            string? skip = root == null ? "repository not found next to the test binary" : null;
            return new TestSuiteDescriptor(_Suite, "Documents", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Links", "Every relative link and anchor leads somewhere", ct => LinksAsync(root!), null, skip),
                new TestCaseDescriptor(_Suite, "Paths", "Every file of the repository that a document names exists", ct => PathsAsync(root!), null, skip),
                new TestCaseDescriptor(_Suite, "Commands", "The tool accepts every waffle command in the documents", ct => CommandsAsync(root!), null, skip),
                new TestCaseDescriptor(_Suite, "Options", "Every option in the documents exists", ct => OptionsAsync(root!), null, skip),
                new TestCaseDescriptor(_Suite, "Complete", "Every command and option of the tool is in a document", ct => CompleteAsync(root!), null, skip),
                new TestCaseDescriptor(_Suite, "Usage", "The usage line of a command lists the same values as its options", ct => UsageAsync()),
                new TestCaseDescriptor(_Suite, "SuiteExample", "The complete example of CASE_FORMAT.md is a valid suite folder", ct => SuiteExampleAsync(root!, ct), null, skip),
                new TestCaseDescriptor(_Suite, "Counts", "TUI.md counts the dimensions and templates that there are", ct => CountsAsync(root!, ct), null, skip),
                new TestCaseDescriptor(_Suite, "TestList", "README.md lists every dimension and built-in test", ct => TestListAsync(root!, ct), null, skip),
                new TestCaseDescriptor(_Suite, "Detects", "Each check notices a mistake", ct => DetectsAsync(root!), null, skip)
            });
        }

        private static List<MarkdownDocument> Load(string root, bool current)
        {
            List<MarkdownDocument> ret = new List<MarkdownDocument>();
            Queue<string> folders = new Queue<string>(new string[] { root });
            while (folders.Count > 0)
            {
                string folder = folders.Dequeue();
                foreach (string child in Directory.GetDirectories(folder).Where(d => !_SkippedFolders.Contains(Path.GetFileName(d)))) folders.Enqueue(child);
                foreach (string file in Directory.GetFiles(folder, "*.md"))
                {
                    string path = Path.GetRelativePath(root, file).Replace('\\', '/');
                    if (!current || !_History.Any(h => path.StartsWith(h, StringComparison.Ordinal))) ret.Add(new MarkdownDocument(path, File.ReadAllText(file)));
                }
            }
            if (ret.Count < 20) throw new InvalidOperationException("Only " + ret.Count + " documents were found.");
            return ret.OrderBy(d => d.Path, StringComparer.Ordinal).ToList();
        }

        private static void None(IEnumerable<string> problems)
        {
            List<string> all = problems.ToList();
            if (all.Count > 0) throw new InvalidOperationException(all.Count + " problems:\n" + String.Join("\n", all.Take(60)));
        }

        private static Task LinksAsync(string root)
        {
            List<MarkdownDocument> documents = Load(root, false);
            DocumentChecker checker = new DocumentChecker(root, documents);
            None(documents.SelectMany(checker.BadLinks).ToList());
            CoreAssert.True(checker.Links > 200, "links compared: " + checker.Links);
            return Task.CompletedTask;
        }

        private static Task PathsAsync(string root)
        {
            List<MarkdownDocument> documents = Load(root, true);
            None(documents.SelectMany(new DocumentChecker(root, documents).BadPaths));
            return Task.CompletedTask;
        }

        private static Task CommandsAsync(string root)
        {
            List<MarkdownDocument> documents = Load(root, true);
            DocumentChecker checker = new DocumentChecker(root, documents);
            None(documents.SelectMany(checker.BadCommands).ToList());
            CoreAssert.True(checker.Commands > 150, "commands compared: " + checker.Commands);
            return Task.CompletedTask;
        }

        private static Task OptionsAsync(string root)
        {
            None(Load(root, true).SelectMany(DocumentChecker.BadOptions));
            return Task.CompletedTask;
        }

        private static Task CompleteAsync(string root)
        {
            None(DocumentChecker.Undocumented(Load(root, true)));
            return Task.CompletedTask;
        }

        private static Task UsageAsync()
        {
            None(DocumentChecker.BadUsage());
            return Task.CompletedTask;
        }

        private static async Task SuiteExampleAsync(string root, CancellationToken token)
        {
            string text = (await File.ReadAllTextAsync(Path.Combine(root, "docs", "CASE_FORMAT.md"), token).ConfigureAwait(false)).Replace("\r\n", "\n", StringComparison.Ordinal);
            InMemorySuiteSource source = new InMemorySuiteSource();
            int files = 0;
            foreach (Match file in Regex.Matches(text, "`my-suites/([^`]+\\.json)`:\n\n```json\n(.*?)\n```", RegexOptions.Singleline))
            {
                source.Add(file.Groups[1].Value, file.Groups[2].Value);
                files++;
            }
            CoreAssert.Equal(3, files, "files of the example");
            SuiteValidationResult result = await new WaffleEvaluator().ValidateSuiteSourceAsync(source, token).ConfigureAwait(false);
            None(result.Errors);
            CoreAssert.Equal(2, result.Templates, "templates");
        }

        private static async Task CountsAsync(string root, CancellationToken token)
        {
            string text = await File.ReadAllTextAsync(Path.Combine(root, "docs", "TUI.md"), token).ConfigureAwait(false);
            SuiteValidationResult found = await new WaffleEvaluator().ValidateSuitesAsync(null, token).ConfigureAwait(false);
            List<string> dimensions = Regex.Matches(text, "(\\d+) (?:behavioral )?dimensions").Select(m => m.Groups[1].Value).Distinct().ToList();
            CoreAssert.Equal(DimensionCatalog.Dimensions.Count.ToString(CultureInfo.InvariantCulture), String.Join(",", dimensions), "dimensions");
            List<string> templates = Regex.Matches(text, "All dimensions \\((\\d+) templates\\)").Select(m => m.Groups[1].Value).ToList();
            CoreAssert.Equal(found.Templates.ToString(CultureInfo.InvariantCulture), String.Join(",", templates), "templates");
        }

        private static async Task TestListAsync(string root, CancellationToken token)
        {
            const string begin = "<!-- tests:begin -->";
            const string end = "<!-- tests:end -->";
            StringBuilder list = new StringBuilder(begin + "\n");
            foreach (Dimension dimension in DimensionCatalog.Dimensions)
            {
                string file = Path.Combine(root, "suites", dimension.Id, dimension.Id + ".json");
                using JsonDocument suite = JsonDocument.Parse(await File.ReadAllTextAsync(file, token).ConfigureAwait(false));
                List<JsonElement> templates = suite.RootElement.GetProperty("templates").EnumerateArray().ToList();
                list.Append("\n### ").Append(dimension.Id).Append("\n\n").Append(dimension.Description).Append(CultureInfo.InvariantCulture, $" {templates.Count} tests.\n\n| Test | Kind | What it does |\n|---|---|---|\n");
                foreach (JsonElement template in templates)
                {
                    bool judged = template.GetProperty("requires").EnumerateArray().Any(r => r.GetString() == "judge");
                    list.Append("| `").Append(template.GetProperty("id").GetString()).Append("` | ").Append(template.GetProperty("kind").GetString()).Append(" | ")
                        .Append(template.GetProperty("description").GetString()!.Replace("|", "\\|", StringComparison.Ordinal)).Append(judged ? " Needs a judge model." : "").Append(" |\n");
                }
            }
            string path = Path.Combine(root, "README.md");
            string have = (await File.ReadAllTextAsync(path, token).ConfigureAwait(false)).Replace("\r\n", "\n", StringComparison.Ordinal);
            int first = have.IndexOf(begin, StringComparison.Ordinal);
            int last = have.IndexOf(end, StringComparison.Ordinal);
            CoreAssert.True(first >= 0 && last > first, "README.md has lost the markers of the list of tests");
            string want = have.Substring(0, first) + list + "\n" + have.Substring(last);
            if (Environment.GetEnvironmentVariable("WAFFLE_UPDATE_TEST_LIST") == "1") await File.WriteAllTextAsync(path, want, token).ConfigureAwait(false);
            else CoreAssert.True(String.Equals(have, want, StringComparison.Ordinal), "README.md does not list the built-in tests as they are. Run this suite with WAFFLE_UPDATE_TEST_LIST=1 and commit the result.");
        }

        private static Task DetectsAsync(string root)
        {
            const string text = "# One `two`: three\n## Same\n## Same\n[a](#one-two-three) [b](#same-1) [c](../README.md#library) [d](https://example.com/x)\n"
                + "[e](#same-2) [f](NOTHING.md) [g](cli.md) [h](../README.md#nothing) [i](https://github.com/jchristn/Waffle/blob/main/docs/NOTHING.md)\n"
                + "`scripts/test.sh` `scripts/nothing.sh` `--seed` `--sede 3` `waffle run --seed 3` `waffle walk` `waffle runner dance` `waffle.json`\n"
                + "```sh\nwaffle run --model m --seed x   # comment --nothing\nwaffle run --model m \\\n  --nothing | jq '.a'\nwaffle run --model m > a.json && waffle pack list\ndotnet run --project src/Waffle.Cli -f net10.0 -- validte\n"
                + "waffle run --dimensions output\nwaffle pack run csharp --model m --access harness\nwaffle compare --baseline a.json\nwaffle journal delete\nwaffle run --access command --command ./agent\n```\n"
                + "```json\n{ \"a\": \"waffle nothing\" }\n```\n";
            MarkdownDocument document = new MarkdownDocument("docs/X.md", text);
            DocumentChecker checker = new DocumentChecker(root, new List<MarkdownDocument> { document });
            CoreAssert.Equal("one-two-three,same,same-1", String.Join(",", document.Anchors), "anchors");
            List<string> links = checker.BadLinks(document);
            CoreAssert.Equal("#same-2|NOTHING.md|cli.md|../README.md#nothing|/docs/NOTHING.md", String.Join("|", new string[] { "#same-2", "NOTHING.md", "cli.md", "../README.md#nothing", "/docs/NOTHING.md" }.Where(l => links.Any(p => p.Contains(l, StringComparison.Ordinal)))), "links that lead nowhere");
            CoreAssert.Equal(5, links.Count, "bad links: " + String.Join("; ", links));
            CoreAssert.Equal("docs/X.md: there is no scripts/nothing.sh", String.Join("; ", checker.BadPaths(document)), "missing files");
            CoreAssert.Equal("docs/X.md: no command has the option --sede", String.Join("; ", DocumentChecker.BadOptions(document)), "unknown options");
            List<string> commands = checker.BadCommands(document);
            CoreAssert.Equal(13, checker.Commands, "commands found");
            CoreAssert.Equal(9, commands.Count, "bad commands: " + String.Join("; ", commands));
            foreach (string needed in new string[] { "--model", "--harness", "--candidate", "--older-than" }) CoreAssert.True(commands.Any(c => c.EndsWith("it needs " + needed, StringComparison.Ordinal)), "an example without " + needed + " is noticed");
            CoreAssert.True(DocumentChecker.Undocumented(new List<MarkdownDocument> { document }).Count > 50, "missing options are noticed");
            return Task.CompletedTask;
        }
    }
}
