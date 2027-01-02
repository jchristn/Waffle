namespace Test.Shared.GeneratorsCoding
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using System.Text.RegularExpressions;
    using Test.Shared.Core;
    using Test.Shared.GeneratorsHard;
    using Test.Shared.GeneratorsText;
    using Touchstone.Core;
    using Waffle.Cases;

    /// <summary>
    /// The code.async.order tests: the key, which a simulated loop gives, is what the program of the prompt prints in asyncio
    /// and Node.js. The loops are the real ones; only their clocks jump to the next timer, so that no test waits.
    /// </summary>
    public static class AsyncTests
    {
        private const string _Suite = "Generators-Async";

        private const string _Python = """
import asyncio, selectors, json
class Jump(selectors.SelectSelector):
    now = 0.0
    def select(self, timeout=None):
        if timeout: Jump.now += timeout
        return super().select(0)
class Loop(asyncio.SelectorEventLoop):
    def __init__(self):
        super().__init__(Jump())
        # The clock of Windows is coarse, and asyncio then treats times that are close as equal. This clock is exact.
        self._clock_resolution = 1e-9
    def time(self): return Jump.now
def run(main):
    with asyncio.Runner(loop_factory=Loop) as runner: runner.run(main)
for text in json.loads(#PROGRAMS#):
    words = []
    exec(text.replace("asyncio.run(", "run("), {"print": words.append, "run": run})
    print(",".join(words))
""";

        private const string _Script = """
(async () => {
  for (const text of #PROGRAMS#) {
    const words = [], timers = [];
    let now = 0;
    const later = (f, ms) => { timers.push({ at: now + ms, f }); };
    new Function("console", "setTimeout", text)({ log: w => words.push(w) }, later);
    await new Promise(r => setImmediate(r));
    while (timers.length > 0) {
      const next = timers.reduce((a, b) => b.at < a.at ? b : a);
      timers.splice(timers.indexOf(next), 1);
      now = next.at;
      next.f();
      await new Promise(r => setImmediate(r));
    }
    console.log(words.join(","));
  }
})();
""";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "code.async", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Sound", "Distinct cases, levels, references that pass and hints that fail", async ct =>
                {
                    await CodingCases.Sound("code.async.order", 5, "CodeGuesser", ct).ConfigureAwait(false);
                }),
                new TestCaseDescriptor(_Suite, "RealRuntimes", "asyncio and Node.js print the words in the order of the key", async ct =>
                {
                    List<CaseInstance> cases = await CodingCases.Many("code.async.order", 60, 20, ct).ConfigureAwait(false);
                    foreach (string language in new string[] { "python", "javascript" })
                    {
                        List<CaseInstance> some = cases.Where(c => c.Parameters["language"] == language).ToList();
                        CoreAssert.True(some.Count > 400 && some.Select(c => c.Parameters["level"]).Distinct(StringComparer.Ordinal).Count() == 5, language + ": " + some.Count);
                        string programs = new JsonArray(some.Select(c => (JsonNode)Regex.Match(HardCases.Prompt(c), @"```\w+\n(.*?)\n```", RegexOptions.Singleline).Groups[1].Value).ToArray()).ToJsonString();
                        string file = language == "python" ? "run.py" : "run.js";
                        string text = language == "python" ? _Python.Replace("#PROGRAMS#", JsonValue.Create(programs)!.ToJsonString(), StringComparison.Ordinal) : _Script.Replace("#PROGRAMS#", programs, StringComparison.Ordinal);
                        string[] printed = (await Runtimes.RunAsync(language == "python" ? Runtimes.Python : "node", new List<string> { file }, new Dictionary<string, string> { { file, text } }, ct).ConfigureAwait(false)).TrimEnd('\n').Split('\n');
                        CoreAssert.Equal(some.Count, printed.Length, "outputs of " + language);
                        for (int i = 0; i < some.Count; i++) CoreAssert.Equal(HardCases.Key(some[i]).Replace(" ", "", StringComparison.Ordinal), printed[i], some[i].CaseId + "\n" + HardCases.Prompt(some[i]));
                    }
                }, skipReason: CodeKeyTests.Missing),
                new TestCaseDescriptor(_Suite, "Replies", "The order passes in any usual notation, and no other order does", async ct =>
                {
                    Dictionary<string, string> args = new Dictionary<string, string> { { "kind", "sequence" }, { "expected", "pear,lime,fig,plum" }, { "options", "pear,lime,fig,plum,kiwi" } };
                    await CodingCases.Judged("computedAnswer", args, ct,
                        "+ANSWER: pear, lime, fig, plum",
                        "+`main` prints pear first, then the tasks start.\n\n**ANSWER: pear, lime, fig, plum**",
                        "+ANSWER: `pear, lime, fig, plum`",
                        "+ANSWER: pear -> lime -> fig -> plum",
                        "+ANSWER: \"pear\", \"lime\", \"fig\", \"plum\".",
                        "+ANSWER: Pear, Lime, Fig, Plum",
                        "+ANSWER: pear lime fig plum",
                        "+Order: pear, fig, lime, plum? No, the sleep of 20 ends first.\nANSWER: pear, lime, fig, plum",
                        "-ANSWER: pear, fig, lime, plum",
                        "-ANSWER: pear, lime, fig",
                        "-ANSWER: pear, lime, fig, plum, kiwi",
                        "-ANSWER: pear, lime, lime, fig, plum",
                        "-The order is pear, then the rest.",
                        "-ANSWER: it depends on the scheduler",
                        "-ANSWER: plum, fig, lime, pear").ConfigureAwait(false);
                })
            });
        }
    }
}
