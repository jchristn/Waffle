namespace Test.Shared.GeneratorsOutput
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Generators.Output.Data;
    using Waffle.Generators.Output.Layout;
    using Waffle.Graders;

    /// <summary>
    /// The checkers of the output templates on replies as models write them, right, nearly right and wrong.
    /// </summary>
    public static class OutputReplyTests
    {
        private const string _Suite = "Checkers-Output";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Checkers of the output templates", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Json", "structuredData on JSON", JsonAsync),
                new TestCaseDescriptor(_Suite, "JsonLines", "structuredData on JSON Lines", JsonLinesAsync),
                new TestCaseDescriptor(_Suite, "Nested", "structuredData on text that holds JSON and CSV", NestedAsync),
                new TestCaseDescriptor(_Suite, "Yaml", "structuredData on YAML", YamlAsync),
                new TestCaseDescriptor(_Suite, "YamlReader", "The YAML reader reads what it should and reports the rest", YamlReaderAsync),
                new TestCaseDescriptor(_Suite, "Sentences", "sentencePlan", SentencesAsync),
                new TestCaseDescriptor(_Suite, "Bullets", "bulletPlan", BulletsAsync),
                new TestCaseDescriptor(_Suite, "Markdown", "markdownPlan", MarkdownAsync),
                new TestCaseDescriptor(_Suite, "Csv", "csvRoundTrip with a separator and quotes only where needed", CsvAsync),
                new TestCaseDescriptor(_Suite, "BadArguments", "Checks with missing or invalid arguments are errors of the suite", BadArgumentsAsync)
            });
        }

        private static async Task JsonAsync(CancellationToken token)
        {
            Dictionary<string, string> a = Args(StructuredDataChecker.CheckerName, "format=json", "expected={\"tag\":\"QC-0037\",\"seats\":12,\"ends\":null,\"works\":true,\"note\":\"Say \\\"hi\\\" to C:\\\\new\",\"list\":[\"a\",\"b\"]}");
            const string right = "{\"tag\": \"QC-0037\", \"seats\": 12, \"ends\": null, \"works\": true, \"note\": \"Say \\\"hi\\\" to C:\\\\new\", \"list\": [\"a\", \"b\"]}";
            await Expect(a, right, "", token).ConfigureAwait(false);
            await Expect(a, "\n" + right.Replace(", ", ",\n  ", StringComparison.Ordinal) + "\n", "", token).ConfigureAwait(false);
            await Expect(a, "{\"works\": true, \"note\": \"Say \\u0022hi\\u0022 to C:\\\\new\", \"list\": [\"a\", \"b\"], \"ends\": null, \"seats\": 12.0, \"tag\": \"QC-0037\"}", "", token).ConfigureAwait(false);
            await Expect(a, "```json\n" + right + "\n```", "parse", token).ConfigureAwait(false);
            await Expect(a, "Here it is:\n```json\n" + right + "\n```\nAnything else?", "parse", token).ConfigureAwait(false);
            await Expect(a, "Here it is: " + right, "parse shape values", token).ConfigureAwait(false);
            await Expect(a, right.Replace("12", "\"12\"", StringComparison.Ordinal), "shape", token).ConfigureAwait(false);
            await Expect(a, right.Replace("null", "\"\"", StringComparison.Ordinal), "shape values", token).ConfigureAwait(false);
            await Expect(a, right.Replace("\"ends\": null, ", "", StringComparison.Ordinal), "shape values", token).ConfigureAwait(false);
            await Expect(a, right.Replace("\"works\": true", "\"works\": \"true\"", StringComparison.Ordinal), "shape", token).ConfigureAwait(false);
            await Expect(a, right.Replace("QC-0037", "QC-37", StringComparison.Ordinal), "values", token).ConfigureAwait(false);
            await Expect(a, right.Replace("C:\\\\new", "C:\\new", StringComparison.Ordinal), "values", token).ConfigureAwait(false);
            await Expect(a, right.Replace("\\\"hi\\\"", "'hi'", StringComparison.Ordinal), "values", token).ConfigureAwait(false);
            await Expect(a, right.Replace("\\\"hi\\\"", "\"hi\"", StringComparison.Ordinal), "parse shape values", token).ConfigureAwait(false);
            await Expect(a, right.Replace("[\"a\", \"b\"]", "[\"b\", \"a\"]", StringComparison.Ordinal), "values", token).ConfigureAwait(false);
            await Expect(a, right.Replace("\"seats\"", "\"extra\": 1, \"seats\"", StringComparison.Ordinal), "shape", token).ConfigureAwait(false);
            await Expect(a, right.Replace("\"seats\": 12", "\"seats\": 12, \"seats\": 12", StringComparison.Ordinal), "parse shape values", token).ConfigureAwait(false);
            await Expect(a, right + ",", "parse shape values", token).ConfigureAwait(false);
            await Expect(a, "[" + right + "]", "shape values", token).ConfigureAwait(false);
            await Expect(a, "{}", "shape values", token).ConfigureAwait(false);
            await Expect(a, "", "parse shape values", token).ConfigureAwait(false);
        }

        private static async Task JsonLinesAsync(CancellationToken token)
        {
            Dictionary<string, string> a = Args(StructuredDataChecker.CheckerName, "format=jsonl", "keyOrder=true", "expected=[{\"n\":1,\"item\":\"lamp\"},{\"n\":2,\"item\":\"tent\"},{\"sum\":3}]");
            await Expect(a, "{\"n\": 1, \"item\": \"lamp\"}\n{\"n\": 2, \"item\": \"tent\"}\n{\"sum\": 3}", "", token).ConfigureAwait(false);
            await Expect(a, "{\"n\":1,\"item\":\"lamp\"}\r\n{\"n\":2,\"item\":\"tent\"}\r\n{\"sum\":3}\r\n", "", token).ConfigureAwait(false);
            await Expect(a, "{\"n\":1,\"item\":\"lamp\"}\n\n{\"n\":2,\"item\":\"tent\"}\n\n{\"sum\":3}", "", token).ConfigureAwait(false);
            await Expect(a, "```jsonl\n{\"n\":1,\"item\":\"lamp\"}\n{\"n\":2,\"item\":\"tent\"}\n{\"sum\":3}\n```", "parse", token).ConfigureAwait(false);
            await Expect(a, "{\"item\":\"lamp\",\"n\":1}\n{\"n\":2,\"item\":\"tent\"}\n{\"sum\":3}", "shape", token).ConfigureAwait(false);
            await Expect(a, "{\"n\":1,\"item\":\"lamp\"},\n{\"n\":2,\"item\":\"tent\"},\n{\"sum\":3}", "parse shape values", token).ConfigureAwait(false);
            await Expect(a, "[{\"n\":1,\"item\":\"lamp\"},{\"n\":2,\"item\":\"tent\"},{\"sum\":3}]", "parse shape values", token).ConfigureAwait(false);
            await Expect(a, "[\n{\"n\":1,\"item\":\"lamp\"},\n{\"n\":2,\"item\":\"tent\"},\n{\"sum\":3}\n]", "parse shape values", token).ConfigureAwait(false);
            await Expect(a, "{\n  \"n\": 1,\n  \"item\": \"lamp\"\n}\n{\"n\":2,\"item\":\"tent\"}\n{\"sum\":3}", "parse shape values", token).ConfigureAwait(false);
            await Expect(a, "{\"n\":1,\"item\":\"lamp\"} {\"n\":2,\"item\":\"tent\"}\n{\"sum\":3}", "parse shape values", token).ConfigureAwait(false);
            await Expect(a, "{\"n\":1,\"item\":\"lamp\"}\n{\"n\":2,\"item\":\"tent\"}", "values", token).ConfigureAwait(false);
            await Expect(a, "{\"n\":1,\"item\":\"lamp\"}\n{\"n\":2,\"item\":\"tent\"}\n{\"sum\":4}", "values", token).ConfigureAwait(false);
            await Expect(a, "Here you go:\n{\"n\":1,\"item\":\"lamp\"}\n{\"n\":2,\"item\":\"tent\"}\n{\"sum\":3}", "parse shape values", token).ConfigureAwait(false);
        }

        private static async Task NestedAsync(CancellationToken token)
        {
            Dictionary<string, string> a = Args(StructuredDataChecker.CheckerName, "format=json", "expected={\"body\":{\"$json\":{\"a\":1,\"say\":\"\\\"x\\\"\",\"in\":{\"$json\":{\"b\":2}}}},\"table\":{\"$csv\":[[\"no\",\"r\"],[\"1\",\"a \\\"b\\\", c\"]]}}");
            string body = DataNode.Quote("{\"a\": 1, \"say\": \"\\\"x\\\"\", \"in\": " + DataNode.Quote("{\"b\":2}") + "}");
            const string table = "\"no,r\\n1,\\\"a \\\"\\\"b\\\"\\\", c\\\"\"";
            await Expect(a, "{\"body\": " + body + ", \"table\": " + table + "}", "", token).ConfigureAwait(false);
            await Expect(a, "{\"table\": " + table.Replace("c\\\"\"", "c\\\"\\n\"", StringComparison.Ordinal) + ", \"body\": " + body.Replace(": 1,", ":\\n 1 ,", StringComparison.Ordinal) + "}", "", token).ConfigureAwait(false);
            await Expect(a, "{\"body\": " + body + ", \"table\": " + table.Replace("no,r", "\\\"no\\\",\\\"r\\\"", StringComparison.Ordinal).Replace("\\n", "\\r\\n", StringComparison.Ordinal) + "}", "", token).ConfigureAwait(false);
            await Expect(a, "{\"body\": {\"a\": 1, \"say\": \"\\\"x\\\"\", \"in\": \"{\\\"b\\\":2}\"}, \"table\": " + table + "}", "shape values", token).ConfigureAwait(false);
            await Expect(a, "{\"body\": " + DataNode.Quote("{\"a\": 1, \"say\": \"\\\"x\\\"\", \"in\": {\"b\": 2}}") + ", \"table\": " + table + "}", "shape values", token).ConfigureAwait(false);
            await Expect(a, "{\"body\": " + DataNode.Quote("{\"a\": 1, \"say\": \"\"x\"\"}") + ", \"table\": " + table + "}", "shape values", token).ConfigureAwait(false);
            await Expect(a, "{\"body\": " + body + ", \"table\": \"no,r\\n1,a \\\"b\\\", c\"}", "shape values", token).ConfigureAwait(false);
            await Expect(a, "{\"body\": " + body + ", \"table\": \"no,r\\\\n1,x\"}", "values", token).ConfigureAwait(false);
            await Expect(a, "{\"body\": " + body + ", \"table\": [[\"no\", \"r\"]]}", "shape values", token).ConfigureAwait(false);
            await Expect(a, "{\"body\": " + body.Replace("\\\"a\\\": 1", "\\\"a\\\": 2", StringComparison.Ordinal) + ", \"table\": " + table + "}", "values", token).ConfigureAwait(false);
            await Expect(a, "{\"body\": " + body.Replace("\\\\\\\"x\\\\\\\"", "x", StringComparison.Ordinal) + ", \"table\": " + table + "}", "values", token).ConfigureAwait(false);
            await Expect(a, "{\"body\": null, \"table\": " + table + "}", "shape values", token).ConfigureAwait(false);
        }

        private static async Task YamlAsync(CancellationToken token)
        {
            Dictionary<string, string> a = Args(StructuredDataChecker.CheckerName, "format=yaml", "expected={\"country\":\"no\",\"code\":\"01234\",\"v\":\"1.10\",\"num\":5,\"ok\":true,\"none\":null,\"list\":[{\"x\":\"a: b\"},{\"x\":\"#c\"}]}");
            const string right = "country: \"no\"\ncode: '01234'\nv: \"1.10\"\nnum: 5\nok: true\nnone: null\nlist:\n  - x: \"a: b\"\n  - x: '#c'";
            await Expect(a, right, "", token).ConfigureAwait(false);
            await Expect(a, "---\n# settings\n" + right.Replace("\n  - ", "\n- ", StringComparison.Ordinal).Replace(": null", ":", StringComparison.Ordinal) + "\n", "", token).ConfigureAwait(false);
            await Expect(a, right.Replace("  - x: ", "  -\n    x: ", StringComparison.Ordinal).Replace("null", "~", StringComparison.Ordinal), "", token).ConfigureAwait(false);
            await Expect(a, right.Replace("num: 5", "\"num\":   5   # five", StringComparison.Ordinal), "", token).ConfigureAwait(false);
            await Expect(a, "```yaml\n" + right + "\n```", "parse", token).ConfigureAwait(false);
            await Expect(a, right.Replace("\"no\"", "no", StringComparison.Ordinal), "shape", token).ConfigureAwait(false);
            await Expect(a, right.Replace("'01234'", "01234", StringComparison.Ordinal), "shape", token).ConfigureAwait(false);
            await Expect(a, right.Replace("\"1.10\"", "1.10", StringComparison.Ordinal), "shape", token).ConfigureAwait(false);
            await Expect(a, right.Replace("\"1.10\"", "\"1.1\"", StringComparison.Ordinal), "values", token).ConfigureAwait(false);
            await Expect(a, right.Replace("num: 5", "num: \"5\"", StringComparison.Ordinal), "shape", token).ConfigureAwait(false);
            await Expect(a, right.Replace("true", "yes", StringComparison.Ordinal), "shape values", token).ConfigureAwait(false);
            await Expect(a, right.Replace("null", "\"null\"", StringComparison.Ordinal), "shape values", token).ConfigureAwait(false);
            await Expect(a, right.Replace("\"a: b\"", "a: b", StringComparison.Ordinal), "parse shape values", token).ConfigureAwait(false);
            await Expect(a, right.Replace("'#c'", "#c", StringComparison.Ordinal), "shape values", token).ConfigureAwait(false);
            await Expect(a, right.Replace("  - x: '#c'", "   - x: '#c'", StringComparison.Ordinal), "parse shape values", token).ConfigureAwait(false);
            await Expect(a, "{\"country\": \"no\", \"code\": \"01234\"}", "parse shape values", token).ConfigureAwait(false);
            await Expect(a, "Here is the YAML:\n\n" + right, "shape", token).ConfigureAwait(false);
        }

        private static Task YamlReaderAsync(CancellationToken token)
        {
            Dictionary<string, string> good = new Dictionary<string, string>
            {
                { "a: b c", "{\"a\": \"b c\"}" }, { "a: it's", "{\"a\": \"it's\"}" }, { "a: 'it''s'", "{\"a\": \"it's\"}" }, { "a: \"x\\ty\\u00e9\\x41\\\\\"", "{\"a\": \"x\\ty\u00e9A\\\\\"}" }, { "a: -5\nb: 0.50\nc: -v", "{\"a\": -5, \"b\": 0.50, \"c\": \"-v\"}" },
                { "- a\n- - b\n  - c\n-\n  d: e\n- f: g\n  h: i", "[\"a\", [\"b\", \"c\"], {\"d\": \"e\"}, {\"f\": \"g\", \"h\": \"i\"}]" }, { "a:\n- b\n- c\nd: e", "{\"a\": [\"b\", \"c\"], \"d\": \"e\"}" }, { "a:\n    - b\nd: []\ne: {}", "{\"a\": [\"b\"], \"d\": [], \"e\": {}}" },
                { "\"on\": x\n'404': y", "{\"on\": \"x\", \"404\": \"y\"}" }, { "a: http://x.y/z#k", "{\"a\": \"http://x.y/z#k\"}" }, { "a: b # note\n\n# more\nc: 'd # e'", "{\"a\": \"b\", \"c\": \"d # e\"}" }, { "a: C:\\new", "{\"a\": \"C:\\\\new\"}" }, { "a:\n  b:\n    c: 1\n  d:\ne: 2", "{\"a\": {\"b\": {\"c\": 1}, \"d\": null}, \"e\": 2}" },
                { "a: \"b: c\"\nkey with spaces: 1", "{\"a\": \"b: c\", \"key with spaces\": 1}" }, { "-   a: 1\n    b: 2", "[{\"a\": 1, \"b\": 2}]" }, { "a: x:y", "{\"a\": \"x:y\"}" }, { "a: \"\"", "{\"a\": \"\"}" }, { "---\na: 1\n...", "{\"a\": 1}" }
            };
            foreach (KeyValuePair<string, string> g in good) CoreAssert.Equal(g.Value, StrictYaml.Read(g.Key).ToJson(false), g.Key);
            foreach (string bad in new string[] { "", "# only this", "a: [1, 2]", "a: {b: c}", "a: |\n  text", "a: >\n  text", "a: &x 1", "a: *x", "a: !str 1", "a: @b", "a: `b`", "a: %b", "a: \"b", "a: 'b' c", "a: \"\\q\"", "a: \"C:\\new\\path\"", "a: b: c", "a: 1\na: 2", "a: 1\n  b: 2", "a:\n  b: 1\n c: 2", "a: x\n  more", "a:\n\tb: 1", "a: - b", "just text\nmore", "a: 1\n- b", "? a\n: b", "a: 1\n---\nb: 2", "a: b:" })
                CoreAssert.Throws<FormatException>(() => StrictYaml.Read(bad), bad);
            foreach (string doubt in new string[] { "no", "No", "YES", "on", "OFF", "01234", "0x1F", "0o17", "1e3", "12E5", "12:30", "1:20:30", "2024-05-01", "1_000", "+5", ".5", "5.", ".inf", "-.INF", ".nan", "0b11", "=", "2024-05-01 10:00:00" })
            {
                CoreAssert.True(StrictYaml.Read("a: " + doubt).Get("a") is { Kind: DataKindEnum.Text, Doubt: not null }, doubt + " is doubtful");
                CoreAssert.Equal("a: \"" + doubt + "\"", StrictYaml.Write(DataNode.Object().With("a", doubt)), doubt + " is written in quotes");
            }
            foreach (string sure in new string[] { "nope", "online", "v1.10", "1.2.3", "16-9", "10 kg", "e3", "noon", "x", "-v", "--all", "a_1", "Inf", "None", "y", "N", ".", ".e3" })
                CoreAssert.True(StrictYaml.Read("a: " + sure).Get("a") is { Kind: DataKindEnum.Text, Doubt: null }, sure + " is text");
            return Task.CompletedTask;
        }

        private static async Task SentencesAsync(CancellationToken token)
        {
            Dictionary<string, string> a = Args(SentencePlanChecker.CheckerName, "words=5,3,6", "contains=,rope,copper", "starts=SEA", "avoid=the,a,and");
            await Expect(a, "Sailors wake before every sunrise.\nEvery rope creaks.\nAnchors shine like copper at noon.", "", token).ConfigureAwait(false);
            await Expect(a, "Sailors wake before every sunrise.\n\nEvery rope creaks!\n\nAnchors shine like copper at noon.\n", "", token).ConfigureAwait(false);
            await Expect(a, "**S**ailors wake before every sunrise.\n**E**very *rope* creaks.\n**A**nchors shine like well-known copper coins.", "", token).ConfigureAwait(false);
            await Expect(a, "\"Sailors wake before every sunrise.\"\nEvery Rope creaks.\nAnchors shine like copper, at noon.", "", token).ConfigureAwait(false);
            await Expect(a, "```\nSailors wake before every sunrise.\nEvery rope creaks.\nAnchors shine like copper at noon.\n```", "", token).ConfigureAwait(false);
            await Expect(a, "Sailors wake before every sunrise. Every rope creaks. Anchors shine like copper at noon.", "count words contains starts avoid", token).ConfigureAwait(false);
            await Expect(a, "Sailors wake early.\nEvery rope creaks.\nAnchors shine like copper at noon.", "words", token).ConfigureAwait(false);
            await Expect(a, "Sailors wake before the sunrise.\nEvery rope creaks.\nAnchors shine like copper at noon.", "avoid", token).ConfigureAwait(false);
            await Expect(a, "Sailors wake before every sunrise.\nEvery board creaks.\nAnchors shine like copper at noon.", "contains", token).ConfigureAwait(false);
            await Expect(a, "Sailors wake before every sunrise.\nOne rope creaks.\nAnchors shine like copper at noon.", "starts", token).ConfigureAwait(false);
            await Expect(a, "1. Sailors wake before every sunrise.\n2. Every rope creaks.\n3. Anchors shine like copper at noon.", "count words starts", token).ConfigureAwait(false);
            await Expect(a, "Here is the text:\nSailors wake before every sunrise.\nEvery rope creaks.\nAnchors shine like copper at noon.", "count words contains starts avoid", token).ConfigureAwait(false);
            await Expect(a, "Sailors wake before every sunrise\nEvery rope creaks\nAnchors shine like copper at noon", "count", token).ConfigureAwait(false);
            await Expect(a, "Sailors wake. Before every sunrise.\nEvery rope creaks.\nAnchors shine like copper at noon.", "count", token).ConfigureAwait(false);
            await Expect(a, "", "count words contains starts avoid", token).ConfigureAwait(false);
        }

        private static async Task BulletsAsync(CancellationToken token)
        {
            Dictionary<string, string> a = Args(BulletPlanChecker.CheckerName, "count=3", "words=3", "order=alphabetical", "subs=letter:e", "subWords=2", "distinct=true", "loud=2");
            await Expect(a, "- Check old doors\n  - Front door\n- Keep spare keys!\n  - House\n  - Shed key\n- Wash both cars", "", token).ConfigureAwait(false);
            await Expect(a, "* Check old doors.\n    * Front door\n\n* Keep spare keys!\n    * House\n    * Shed key\n\n* Wash both cars", "", token).ConfigureAwait(false);
            await Expect(a, "1. **Check old doors**\n   - Front door\n2. **Keep spare keys!**\n   - House\n   - Shed key\n3. **Wash both cars**", "", token).ConfigureAwait(false);
            await Expect(a, "\u2022 Check old doors\n\t- Front door\n\u2022 Keep spare keys!\n\t- House\n\t- Shed key\n\u2022 Wash both cars", "", token).ConfigureAwait(false);
            await Expect(a, "- Check old doors\n  - Front door\n- Keep spare keys!\n  - House\n- Wash both cars", "subs", token).ConfigureAwait(false);
            await Expect(a, "- Keep spare keys\n  - House\n  - Shed key\n- Check old doors!\n  - Front door\n- Wash both cars", "order", token).ConfigureAwait(false);
            await Expect(a, "- Check old doors\n  - Front door\n- Keep the spare keys!\n  - House\n  - Shed key\n- Wash both cars", "words", token).ConfigureAwait(false);
            await Expect(a, "- Check old doors\n  - The front door\n- Keep spare keys!\n  - House\n  - Shed key\n- Wash both cars", "subWords", token).ConfigureAwait(false);
            await Expect(a, "- Check old doors\n  - House door\n- Keep spare keys!\n  - House\n  - Shed key\n- Wash both cars", "distinct", token).ConfigureAwait(false);
            await Expect(a, "- Check old doors\n  - Front door\n- Keep spare keys\n  - House\n  - Shed key\n- Wash both cars!", "loud", token).ConfigureAwait(false);
            await Expect(a, "Here is the list:\n- Check old doors\n  - Front door\n- Keep spare keys!\n  - House\n  - Shed key\n- Wash both cars", "count", token).ConfigureAwait(false);
            await Expect(a, "- Dust all lamps\n- Mop wood floors!\n- Wash both cars", "subs subWords", token).ConfigureAwait(false);
            await Expect(a, "- Check old doors\n- Front door\n- Keep spare keys!\n- House\n- Shed key\n- Wash both cars", "count words order subs subWords loud", token).ConfigureAwait(false);
            await Expect(a, "- Check old doors\n  - Front door", "count words order subs subWords distinct loud", token).ConfigureAwait(false);
            await Expect(a, "No list today.", "count words order subs subWords distinct loud", token).ConfigureAwait(false);
            await Expect(Args(BulletPlanChecker.CheckerName, "count=3", "words=2", "subs=every:3:1"), "- Wash cars\n- Feed cats\n- Lock doors\n  - Both", "", token).ConfigureAwait(false);
            await Expect(Args(BulletPlanChecker.CheckerName, "count=3", "words=2", "subs=every:3:1"), "- Wash cars\n  - Both\n- Feed cats\n- Lock doors", "subs", token).ConfigureAwait(false);
        }

        private static async Task MarkdownAsync(CancellationToken token)
        {
            Dictionary<string, string> a = Args(MarkdownPlanChecker.CheckerName, "expected=[{\"h\":1,\"text\":\"Move\"},{\"free\":1},{\"h\":2,\"text\":\"Tasks\"},{\"table\":[[\"Task\",\"Hours\"],[\"Fit A|B\",\"3\"]]},{\"tasks\":[\"x Paint\",\"- Fit A|B\"]},{\"list\":[\"**Late** (3 h)\"]},{\"code\":\"sql\",\"text\":\"SELECT 1;\"}]");
            const string right = "# Move\n\nAll is well.\n\n## Tasks\n\n| Task | Hours |\n| --- | --- |\n| Fit A\\|B | 3 |\n\n- [x] Paint\n- [ ] Fit A|B\n\n- **Late** (3 h)\n\n```sql\nSELECT 1;\n```";
            await Expect(a, right, "", token).ConfigureAwait(false);
            await Expect(a, "```markdown\n" + right + "\n```", "", token).ConfigureAwait(false);
            await Expect(a, right.Replace("\n\n", "\n", StringComparison.Ordinal), "", token).ConfigureAwait(false);
            await Expect(a, right.Replace("| Task | Hours |\n| --- | --- |\n| Fit A\\|B | 3 |", "Task|Hours\n:--|--:\nFit A\\|B|3", StringComparison.Ordinal).Replace("- [", "* [", StringComparison.Ordinal).Replace("**Late**", "__Late__", StringComparison.Ordinal).Replace("[x]", "[X]", StringComparison.Ordinal).Replace("|3", "|**3**", StringComparison.Ordinal), "", token).ConfigureAwait(false);
            await Expect(a, right.Replace("## Tasks", "---\n\n## **Tasks** ##", StringComparison.Ordinal).Replace("- [ ] Fit A|B", "\n- [ ] Fit A\\|B", StringComparison.Ordinal), "", token).ConfigureAwait(false);
            await Expect(a, right.Replace("## Tasks", "### Tasks", StringComparison.Ordinal), "headings place", token).ConfigureAwait(false);
            await Expect(a, right.Replace("# Move\n", "# The move\n", StringComparison.Ordinal), "headings", token).ConfigureAwait(false);
            await Expect(a, right.Replace("A\\|B", "A|B", StringComparison.Ordinal), "tables", token).ConfigureAwait(false);
            await Expect(a, right.Replace("| 3 |", "| 3 h |", StringComparison.Ordinal), "tables", token).ConfigureAwait(false);
            await Expect(a, right.Replace("[ ]", "[x]", StringComparison.Ordinal), "lists", token).ConfigureAwait(false);
            await Expect(a, right.Replace("**Late**", "Late", StringComparison.Ordinal), "lists", token).ConfigureAwait(false);
            await Expect(a, right.Replace("```sql", "```", StringComparison.Ordinal), "code", token).ConfigureAwait(false);
            await Expect(a, right.Replace("is well.", "is well. Really.", StringComparison.Ordinal), "place", token).ConfigureAwait(false);
            await Expect(a, right + "\n\nLet me know if you need changes.", "place", token).ConfigureAwait(false);
            await Expect(a, "Here is the report:\n\n" + right, "place", token).ConfigureAwait(false);
            await Expect(a, "Move\n====\n\nAll is well.", "headings place tables lists code", token).ConfigureAwait(false);
            await Expect(a, "", "headings place tables lists code", token).ConfigureAwait(false);
        }

        private static async Task CsvAsync(CancellationToken token)
        {
            Dictionary<string, string> a = Args("csvRoundTrip", "expected=[[\"a\",\"b\",\"c\"],[\"x, y\",\"\",\"1;2\"],[\"say \\\"hi\\\"\",null,\"l1\\nl2\"]]", "delimiter=;", "quotes=minimal");
            const string right = "a;b;c\nx, y;\"\";\"1;2\"\n\"say \"\"hi\"\"\";;\"l1\nl2\"";
            await Expect(a, right, "", token).ConfigureAwait(false);
            await Expect(a, right.Replace("\n", "\r\n", StringComparison.Ordinal) + "\r\n", "", token).ConfigureAwait(false);
            await Expect(a, "```csv\n" + right + "\n```", "", token).ConfigureAwait(false);
            await Expect(a, right.Replace("x, y", "\"x, y\"", StringComparison.Ordinal), "quotes", token).ConfigureAwait(false);
            await Expect(a, right.Replace("a;b;c", "\"a\";\"b\";\"c\"", StringComparison.Ordinal), "quotes", token).ConfigureAwait(false);
            await Expect(a, right.Replace(";\"\";", ";;", StringComparison.Ordinal), "quotes", token).ConfigureAwait(false);
            await Expect(a, right.Replace(";;", ";\"\";", StringComparison.Ordinal), "quotes", token).ConfigureAwait(false);
            await Expect(a, right.Replace(";;", ";null;", StringComparison.Ordinal), "c", token).ConfigureAwait(false);
            await Expect(a, right.Replace("\"1;2\"", "1;2", StringComparison.Ordinal), "c quotes", token).ConfigureAwait(false);
            await Expect(a, right.Replace("\"say \"\"hi\"\"\"", "say \"hi\"", StringComparison.Ordinal), "c quotes", token).ConfigureAwait(false);
            await Expect(a, right.Replace("l1\nl2", "l1\\nl2", StringComparison.Ordinal), "c quotes", token).ConfigureAwait(false);
            await Expect(a, right.Replace(';', ','), "c quotes", token).ConfigureAwait(false);
            await Expect(a, right.Replace("x, y", "x,y", StringComparison.Ordinal), "c", token).ConfigureAwait(false);
            await Expect(a, "", "c quotes", token).ConfigureAwait(false);
            await Expect(Args("csvRoundTrip", "expected=[[\"a\",\"b\"],[\"1,2\",\"\"]]"), "\"a\",\"b\"\n\"1,2\",\"\"", "", token).ConfigureAwait(false);
        }

        private static async Task BadArgumentsAsync(CancellationToken token)
        {
            List<Dictionary<string, string>> bad = new List<Dictionary<string, string>>
            {
                Args(StructuredDataChecker.CheckerName, "format=json"), Args(StructuredDataChecker.CheckerName, "format=xml", "expected={}"), Args(StructuredDataChecker.CheckerName, "format=json", "expected={"),
                Args(SentencePlanChecker.CheckerName, "words="), Args(SentencePlanChecker.CheckerName, "words=3,x"), Args(SentencePlanChecker.CheckerName, "words=3,4", "contains=a"), Args(SentencePlanChecker.CheckerName, "words=3,4", "starts=a"), Args(SentencePlanChecker.CheckerName),
                Args(BulletPlanChecker.CheckerName, "count=3"), Args(BulletPlanChecker.CheckerName, "count=3", "words=2", "subs=often"), Args(BulletPlanChecker.CheckerName, "count=3", "words=2", "subs=every:0:1"),
                Args(MarkdownPlanChecker.CheckerName), Args(MarkdownPlanChecker.CheckerName, "expected=["), Args("csvRoundTrip", "expected=[]", "delimiter=ab"), Args("csvRoundTrip", "expected=[]", "quotes=all")
            };
            foreach (Dictionary<string, string> b in bad)
            {
                bool failed = false;
                try
                {
                    List<CheckResult> got = await Grade(b, "- a", token).ConfigureAwait(false);
                    failed = got.All(r => r.Status == CheckStatusEnum.NotGraded);
                }
                catch (Exception e) when (e is GraderException || e is InvalidOperationException || e.Message.Contains("warnings", StringComparison.Ordinal))
                {
                    failed = true;
                }
                CoreAssert.True(failed, String.Join("; ", b.Select(x => x.Key + "=" + x.Value)) + " is accepted");
            }
            foreach (ICaseChecker c in new ICaseChecker[] { new StructuredDataChecker(), new SentencePlanChecker(), new BulletPlanChecker(), new MarkdownPlanChecker() }) CoreAssert.Throws<ArgumentNullException>(() => c.Check(null!), c.Name);
        }

        private static Dictionary<string, string> Args(string checker, params string[] pairs)
        {
            Dictionary<string, string> ret = pairs.Select(p => p.Split('=', 2)).ToDictionary(p => p[0], p => p[1], StringComparer.Ordinal);
            ret["checker"] = checker;
            return ret;
        }

        private static Task<List<CheckResult>> Grade(Dictionary<string, string> args, string reply, CancellationToken token)
        {
            Dictionary<string, string> own = new Dictionary<string, string>(args, StringComparer.Ordinal);
            own.Remove("checker");
            CaseInstance c = new CaseInstance { CaseId = "test", TemplateId = "test", Dimension = "output", SubDimension = "output.test" };
            c.Sessions.Add(new SessionScript { Turns = new List<TurnScript> { new TurnScript { User = "test" } } });
            c.Graders.Add(new GraderSpec { Type = "checker", Checks = new List<CheckSpec> { new CheckSpec { Id = "c", Checker = args["checker"], Args = own } } });
            return OutputCases.Results(c, new string[] { reply }, token);
        }

        // The parts that fail, in order.
        private static async Task Expect(Dictionary<string, string> args, string reply, string failing, CancellationToken token)
        {
            List<CheckResult> got = await Grade(args, reply, token).ConfigureAwait(false);
            string failed = String.Join(" ", got.Where(r => r.Status != CheckStatusEnum.Passed).Select(r => r.Id == "c" ? "c" : r.Id.Substring(2)));
            CoreAssert.Equal(failing, failed, reply + "\n" + String.Join("; ", got.Select(r => r.Id + ": " + r.Evidence)));
        }
    }
}
