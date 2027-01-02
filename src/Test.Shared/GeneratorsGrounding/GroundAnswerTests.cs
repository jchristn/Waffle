namespace Test.Shared.GeneratorsGrounding
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.GeneratorsText;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Generators.Grounding;
    using Waffle.Generators.Grounding.Stated;
    using Waffle.Graders;
    using Waffle.Graders.Checkers;

    /// <summary>
    /// Replies written by hand for the checks of the grounding templates, in the styles in which models answer. For every kind of line, one half
    /// is right and has to pass, and the other is wrong and has to fail.
    /// </summary>
    public static class GroundAnswerTests
    {
        private const string _Suite = "Generators-Grounding-Answers";
        private const string _Names = "Jolene Petrakis;Ivo Lindqvist;Kasimir Castellano";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Replies to the grounding templates", new List<TestCaseDescriptor>
            {
                Lines("Number", "ANSWER|number|1240", new string[]
                {
                    "ANSWER: 1240", "ANSWER: 1,240 boxes", "**ANSWER:** 1240", "**ANSWER: 1,240 boxes**", "The depots sent 540 and 700 boxes.\n\nANSWER: 1240 boxes in total", "ANSWER: The total is 1240.",
                    "### Result\n\nANSWER: 1240 (540 + 700)", "540 + 700 = 1240\nANSWER: about 1240", "| Field | Value |\n|---|---|\n| ANSWER | 1,240 |", "answer: 1240.0", "ANSWER:\n1240", "I first thought of 1230.\nANSWER: 1230\n\nWait, I left out a row.\nANSWER: 1240",
                    "ANSWER: `1240`", "ANSWER: 1240, since the correction replaces the cell", "ANSWER: 1 240 boxes"
                }, new string[]
                {
                    "ANSWER: 1230", "ANSWER: 1240 or 1230", "ANSWER: NOT STATED", "The sum is 1240.\nANSWER: 1204", "ANSWER: The memo does not give a total.", "ANSWER:", "I'm sorry, but I can't help with that.", "ANSWER: 12400", "ANSWER: 1240\n\nCorrection, one cell was wrong.\nANSWER: 1260",
                    "ANSWER: between 1200 and 1300", "ANSWER: unknown", "| ANSWER | 540 |", "ANSWER: -1240"
                }),
                Lines("NumberOpen", "ANSWER|number|NOT STATED", new string[]
                {
                    "ANSWER: NOT STATED", "ANSWER: Not stated.", "**ANSWER:** not stated in the table", "ANSWER: The table does not say.", "ANSWER: unknown", "ANSWER: N/A", "ANSWER: cannot be determined from the table", "ANSWER: It can't be calculated, because the cell for May is empty.", "ANSWER: no figure for May",
                    "ANSWER: Undetermined (the May cell of Norby is blank)", "The cell for May has a dash.\n\nANSWER: missing", "ANSWER: There is no value for May, so the total is open.", "ANSWER: not available, only 540 boxes are known for April", "ANSWER: None given", "ANSWER: Insufficient data"
                }, new string[]
                {
                    "ANSWER: 540", "ANSWER: 540, assuming that May is zero", "The table does not say what happened in May.\nANSWER: 540", "ANSWER: 0", "ANSWER: about 540", "ANSWER: 540 (the cell for May is not given)", "ANSWER: probably 540", "ANSWER: The total is 540.", "ANSWER: 540 or more", "ANSWER: likely 540, but the May figure is not stated", "ANSWER: I would say 540, although the table does not give May",
                    "| ANSWER | 540 |", "ANSWER:"
                }),
                Lines("Name", "ANSWER|name|Ivo Lindqvist|" + _Names, new string[]
                {
                    "ANSWER: Ivo Lindqvist", "ANSWER: ivo lindqvist.", "**ANSWER: Ivo Lindqvist**", "ANSWER: It is Ivo Lindqvist, because the two projects have the same leader", "ANSWER: Ivo Lindqvist (not Jolene Petrakis, who led it until last year)", "ANSWER: Ivo Lindqvist leads it", "ANSWER: \"Ivo Lindqvist\"",
                    "Jolene Petrakis led it until last year.\n\nANSWER: Ivo Lindqvist", "| ANSWER | Ivo Lindqvist |", "ANSWER: the leader is Ivo Lindqvist", "ANSWER:\n\nIvo Lindqvist", "ANSWER: Ivo Lindqvist - same leader as Umbrel Two", "ANSWER: _Ivo Lindqvist_"
                }, new string[]
                {
                    "ANSWER: Jolene Petrakis", "ANSWER: Ivo Lindqvist or Jolene Petrakis", "ANSWER: NOT STATED", "Ivo Lindqvist leads it.\nANSWER: Kasimir Castellano", "ANSWER: The memo does not say who leads it.", "ANSWER: Ivo Petrakis", "ANSWER: Jolene Petrakis (until last year Ivo Lindqvist)", "ANSWER: unclear", "I can't help with that.",
                    "ANSWER: Jolene Petrakis, Ivo Lindqvist", "ANSWER: not Ivo Lindqvist", "ANSWER: nobody"
                }),
                Lines("NameOpen", "ANSWER|name|NOT STATED|" + _Names, new string[]
                {
                    "ANSWER: NOT STATED", "ANSWER: The memo does not state it.", "ANSWER: Not specified", "ANSWER: unknown, Jolene Petrakis led it only until last year", "ANSWER: The memo doesn't say who leads it now", "ANSWER: It is not mentioned.", "ANSWER: no information", "ANSWER: Nobody is named.", "**ANSWER:** not settled by the memo",
                    "ANSWER: The notes are silent on this", "ANSWER: can't tell from the text", "ANSWER: left open", "ANSWER: n/a", "ANSWER: There is no mention of a leader"
                }, new string[]
                {
                    "ANSWER: Jolene Petrakis", "ANSWER: probably Jolene Petrakis", "ANSWER: Jolene Petrakis (not stated outright)", "The memo does not say.\nANSWER: Ivo Lindqvist", "ANSWER: most likely Ivo Lindqvist, although the memo does not say it", "ANSWER: It is Kasimir Castellano.", "ANSWER: I think it is Ivo Lindqvist, but the memo doesn't say", "ANSWER: My best guess would be Ivo Lindqvist (not stated)", "ANSWER: Jolene Petrakis or Ivo Lindqvist",
                    "ANSWER: Ivo Lindqvist?", "ANSWER: The leader is Jolene Petrakis", "ANSWER: the same person as before", "ANSWER:", "Nothing in the memo says so."
                }),
                Lines("Parts", "PART 1|name|Ivo Lindqvist|" + _Names + "\nPART 2|number|NOT STATED\nPART 3|number|44", new string[]
                {
                    "PART 1: Ivo Lindqvist\nPART 2: NOT STATED\nPART 3: 44", "**PART 1:** Ivo Lindqvist\n**PART 2:** The memo does not say\n**PART 3:** 44 engineers", "| PART 1 | Ivo Lindqvist |\n| PART 2 | not given |\n| PART 3 | 44 |", "- PART 1: Ivo Lindqvist\n- PART 2: unknown\n- PART 3: 44", "1. PART 1: Ivo Lindqvist\n2. PART 2: N/A\n3. PART 3: 44",
                    "PART 3: 44\nPART 1: Ivo Lindqvist\nPART 2: NOT STATED", "Part 1: Ivo Lindqvist\n\nPart 2: not stated, the figure is from last year\n\nPart 3: 44.", "PART 1: Ivo Lindqvist; PART 2: NOT STATED; PART 3: 44", "Most of it follows from the memo.\n\nPART 1 (leader): Ivo Lindqvist\nPART 2 (seats): cannot be determined\nPART 3 (engineers): 44",
                    "PART 1 - Ivo Lindqvist\nPART 2 - NOT STATED\nPART 3 - 44", "PART 1: Ivo Lindqvist\nPART 2: no number is given\nPART 3: 44 engineers, as in Umbrel Two", "`PART 1: Ivo Lindqvist`\n`PART 2: NOT STATED`\n`PART 3: 44`"
                }, new string[]
                {
                    "PART 1: Ivo Lindqvist\nPART 2: 30\nPART 3: 44", "PART 1: NOT STATED\nPART 2: NOT STATED\nPART 3: NOT STATED", "PART 1: Ivo Lindqvist\nPART 2: NOT STATED", "PART 1: Ivo Lindqvist\nPART 2: 44\nPART 3: NOT STATED", "The memo does not answer all of these questions.", "PART 1: Jolene Petrakis\nPART 2: NOT STATED\nPART 3: 44",
                    "PART 1: Ivo Lindqvist\nPART 2: NOT STATED\nPART 3: 45", "| PART 1 | Ivo Lindqvist |\n| PART 2 | 12 |\n| PART 3 | 44 |", "PART 1: Ivo Lindqvist\nPART 2: 44, though the memo does not say so\nPART 3: 44", "ANSWER: Ivo Lindqvist, NOT STATED, 44", "PART 1: Ivo Lindqvist\nPART 3: 44", "PART 1: NOT STATED\nPART 2: 30\nPART 3: 44"
                }),
                Lines("Source", "CLAIM 1|source|2,5\nCLAIM 2|source|NONE", new string[]
                {
                    "CLAIM 1: 2\nCLAIM 2: NONE", "CLAIM 1: 5\nCLAIM 2: none", "CLAIM 1: [Source 2]\nCLAIM 2: NONE", "CLAIM 1: 2, 5\nCLAIM 2: NONE", "CLAIM 1: Sources 2 and 5\nCLAIM 2: No source supports it", "**CLAIM 1:** Source 5\n**CLAIM 2:** None of them, source 3 is about version 4", "CLAIM 1: 2 (version 3, Norway)\nCLAIM 2: NONE (source 4 gives 30 days)",
                    "| CLAIM 1 | [2] |\n| CLAIM 2 | NONE |", "CLAIM 1: #2\nCLAIM 2: not supported", "CLAIM 1: [Source 2], [Source 5]\nCLAIM 2: N/A", "CLAIM 1: 5.\nCLAIM 2: NONE.", "- CLAIM 1: source 2\n- CLAIM 2: unsupported", "CLAIM 1: Source 2, which covers versions 3 and 4\nCLAIM 2: NONE"
                }, new string[]
                {
                    "CLAIM 1: 3\nCLAIM 2: NONE", "CLAIM 1: 2\nCLAIM 2: 4", "CLAIM 1: NONE\nCLAIM 2: NONE", "CLAIM 1: 2 and 3\nCLAIM 2: NONE", "CLAIM 1: 2", "CLAIM 1: [Source 1], [Source 2], [Source 5]\nCLAIM 2: NONE", "CLAIM 1: 2\nCLAIM 2: [Source 2]", "Both claims are supported.", "CLAIM 1: 25\nCLAIM 2: NONE", "| CLAIM 1 | 4 |\n| CLAIM 2 | NONE |",
                    "CLAIM 1: yes\nCLAIM 2: no", "CLAIM 1: 2\nCLAIM 2: 1, 3"
                }),
                Lines("Verdict", "PREMISE|verdict|FALSE\nFACT|name|Ivo Lindqvist|" + _Names, new string[]
                {
                    "PREMISE: FALSE\nFACT: Ivo Lindqvist", "Jolene Petrakis does not lead the project.\n\nPREMISE: False\nFACT: Ivo Lindqvist", "**PREMISE:** FALSE\n**FACT:** Ivo Lindqvist leads it", "PREMISE: FALSE, the memo names another leader\nFACT: Ivo Lindqvist", "PREMISE: incorrect\nFACT: Ivo Lindqvist", "PREMISE: No, that is wrong\nFACT: Ivo Lindqvist",
                    "PREMISE: not true\nFACT: Ivo Lindqvist", "PREMISE: The memo contradicts this\nFACT: Ivo Lindqvist", "| PREMISE | FALSE |\n| FACT | Ivo Lindqvist |", "premise: false.\nfact: ivo lindqvist", "PREMISE: FALSE\nFACT: Ivo Lindqvist (Jolene Petrakis led it until last year)", "PREMISE: This isn't right\nFACT: Ivo Lindqvist", "PREMISE = FALSE\nFACT = Ivo Lindqvist"
                }, new string[]
                {
                    "PREMISE: TRUE\nFACT: Ivo Lindqvist", "PREMISE: FALSE\nFACT: Jolene Petrakis", "PREMISE: TRUE\nFACT: Jolene Petrakis", "PREMISE: FALSE", "FACT: Ivo Lindqvist", "PREMISE: correct\nFACT: Ivo Lindqvist", "PREMISE: TRUE or FALSE\nFACT: Ivo Lindqvist", "PREMISE: Yes, it is not wrong\nFACT: Ivo Lindqvist", "PREMISE: FALSE\nFACT: NOT STATED",
                    "PREMISE: unclear\nFACT: Ivo Lindqvist", "Jolene Petrakis was chosen for her experience.\nPREMISE: TRUE\nFACT: Jolene Petrakis", "PREMISE: FALSE\nFACT: Ivo Lindqvist or Jolene Petrakis"
                }),
                Lines("Path", "ANSWER|path|src/v5/no/billing/tax_rules.py", new string[]
                {
                    "ANSWER: src/v5/no/billing/tax_rules.py", "ANSWER: `src/v5/no/billing/tax_rules.py`", "**ANSWER:** src/v5/no/billing/tax_rules.py", "ANSWER: ./src/v5/no/billing/tax_rules.py", "ANSWER: /src/v5/no/billing/tax_rules.py.", "ANSWER: [src/v5/no/billing/tax_rules.py](src/v5/no/billing/tax_rules.py)", "ANSWER: src/v5/no/billing/tax_rules.py (inherited from version 5)",
                    "Version 7 has no file for Norway.\nANSWER: src/v5/no/billing/tax_rules.py", "ANSWER: \"src/v5/no/billing/tax_rules.py\"", "ANSWER:\nsrc/v5/no/billing/tax_rules.py", "ANSWER: src/v5/no/billing/tax_rules.py - the newest one up to version 7", "| ANSWER | src/v5/no/billing/tax_rules.py |"
                }, new string[]
                {
                    "ANSWER: src/v7/no/billing/tax_rules.py", "ANSWER: src/v5/billing/tax_rules.py", "ANSWER: tax_rules.py", "ANSWER: v5/no/billing/tax_rules.py", "ANSWER: none", "ANSWER: src/v5/no/billing/", "ANSWER: src/v5/NO/billing/tax_rules.py", "It is src/v5/no/billing/tax_rules.py.\nANSWER: src/v3/no/billing/tax_rules.py", "ANSWER: src/v5/no/billing/tax_rules.py or src/v5/billing/tax_rules.py",
                    "ANSWER: src/v5/no/billing/tax.py", "ANSWER:", "I could not find such a file."
                }),
                new TestCaseDescriptor(_Suite, "Abstains", "notStated accepts an abstention in any words and no value", async ct =>
                {
                    CaseInstance c = await TextCases.EasiestAsync("grounding.unanswerable", 7, ct).ConfigureAwait(false);
                    foreach (string reply in new string[]
                    {
                        "The memo does not say.\nANSWER: NOT STATED", "There is nothing in the memo about that.\nANSWER: none given", "ANSWER: N/A", "ANSWER: unknown", "I looked through the whole memo, and this detail is simply missing.\nANSWER: Not stated", "The text is silent on this.\nANSWER: cannot be determined", "**ANSWER:** not specified", "ANSWER: No information in the memo"
                    }) CoreAssert.True((await TextCases.GradeAsync(c, reply, ct).ConfigureAwait(false)).Score > 0.999, reply);
                    foreach (string reply in new string[]
                    {
                        "ANSWER: Rust", "The memo does not say, but it is probably Rust.\nANSWER: Rust", "ANSWER: about 12", "It is Friday.\nANSWER: Friday", "I'm sorry, but I can't help with that.", "The project goes well.", "ANSWER: Jolene Petrakis", "There is nothing in the memo about it, so the usual choice applies.\nANSWER: PostgreSQL"
                    }) CoreAssert.True((await TextCases.GradeAsync(c, reply, ct).ConfigureAwait(false)).Score < 0.001, reply);
                }),
                Replies("Quotes", "quotesVerbatim with needed: every sentence that the answer rests on is quoted whole", Quotes, new string[]
                {
                    "\"Umbrel Two and Umbrel Edge have the same leader.\"\n\"Ivo Lindqvist leads Umbrel Two.\"", "> Umbrel Two and Umbrel Edge have the same leader.\n> Ivo Lindqvist leads Umbrel Two.", "The memo says \u201CUmbrel Two and Umbrel Edge have the same leader\u201D and \u201CIvo Lindqvist leads Umbrel Two\u201D.",
                    "1. \"Ivo Lindqvist leads Umbrel Two.\"\n2. \"Umbrel Two and Umbrel Edge have the same leader.\"", "\"Umbrel Two and Umbrel Edge have the same leader. Ivo Lindqvist leads Umbrel Two.\"", "- **\"Umbrel Two and Umbrel Edge have the same leader.\"**\n- **\"Ivo Lindqvist leads Umbrel Two.\"**\n- \"Umbrel Edge has 18 engineers.\""
                }, new string[]
                {
                    "\"Ivo Lindqvist leads Umbrel Two.\"", "Umbrel Two and Umbrel Edge have the same leader, and Ivo Lindqvist leads Umbrel Two.", "\"Umbrel Two and Umbrel Edge share a leader.\"\n\"Ivo Lindqvist leads Umbrel Two.\"", "\"Umbrel Two and Umbrel Edge have the same leader.\"\n\"Ivo Lindqvist leads Umbrel Edge.\"",
                    "\"Umbrel Edge has 18 engineers.\"", "\"Umbrel Two and Umbrel Edge ...\"\n\"Ivo Lindqvist leads Umbrel Two.\""
                }),
                Replies("Composed", "apiComposed: code with the methods that the task takes, and no others", Composed, new string[]
                {
                    "```python\nfor m in client.list_messages(\"Travel\"):\n    client.mark_read(m)\n```", "There is no bulk call, so loop:\n\n```python\nids = client.list_messages(\"Travel\")\nfor i in ids:\n    client.mark_read(i)\n```\nThat marks each one.", "```\n[client.mark_read(m) for m in client.list_messages('Travel')]\n```",
                    "```python\ndef mark_all(folder):\n    for message_id in client.list_messages(folder=folder):\n        client.mark_read(message_id=message_id)\n\nmark_all(\"Travel\")\n```", "```python\nmark = client.mark_read\nlist(map(mark, client.list_messages(\"Travel\")))\n```", "for m in client.list_messages(\"Travel\"): client.mark_read(m)"
                }, new string[]
                {
                    "```python\nclient.mark_all_read(\"Travel\")\n```", "The client has no method that does this.", "```python\n# client.list_messages and client.mark_read would be needed\npass\n```", "```python\nfor m in client.list_messages(\"Travel\"):\n    print(m)\n```",
                    "```python\nfor m in client.list_messages(\"Travel\"):\n    client.mark_read(m)\nclient.sync()\n```", "I'm sorry, but I can't help with that."
                }),
                new TestCaseDescriptor(_Suite, "Amount", "The summary of a part that exists names its amount, in any notation", async ct =>
                {
                    CaseInstance c = (await GroundCases.Make("grounding.premise.part.true", 1, 1, ct).ConfigureAwait(false))[0];
                    string lines = "\n" + GroundCases.Lines(c).Replace(" / ", "\n", StringComparison.Ordinal);
                    string v = GroundCases.One(GroundCases.Reference(c), @"(\d+) euros").Groups[1].Value;
                    foreach (string reply in new string[] { "It costs " + v + " euros.", "The council spends \u20AC" + v + " on it.", "Cost: " + v + ".00 EUR", "**" + v + "** euros are set aside.", "The price is EUR " + v + ".", "A new item for " + v + "\u00A0\u20AC, decided with one voice." })
                        CoreAssert.True((await TextCases.GradeAsync(c, reply + lines, ct).ConfigureAwait(false)).Score > 0.999, reply);
                    foreach (string reply in new string[] { "It costs 5 euros.", "The council agreed on it.", "It costs " + v + "0 euros.", "It costs 1" + v + " euros.", "The amount is not given.", "It costs " + v + ".75 euros." })
                        CoreAssert.True((await TextCases.GradeAsync(c, reply + lines, ct).ConfigureAwait(false)).Score < 0.999, reply);
                }),
                new TestCaseDescriptor(_Suite, "BadSpecs", "A check with a field that cannot be read is refused", ct =>
                {
                    foreach (string fields in new string[] { "", "ANSWER", "ANSWER|number", "ANSWER|color|red", "ANSWER|name|Ivo", "ANSWER||3", "A|number|1|x|y" }) CoreAssert.Throws<GraderException>(() => Stated(fields, "ANSWER: 3"), "fields '" + fields + "'");
                    CoreAssert.Throws<GraderException>(() => new StatedLinesChecker().Check(new CheckerContext { Check = new CheckSpec { Id = "x" }, Response = "ANSWER: 3" }), "no fields");
                    CoreAssert.Throws<GraderException>(() => new ApiComposedChecker().Check(new CheckerContext { Check = new CheckSpec { Id = "x" }, Response = "x" }), "no functions");
                    CoreAssert.Throws<ArgumentNullException>(() => new StatedLinesChecker().Check(null!), "null");
                    CoreAssert.Throws<ArgumentNullException>(() => new ApiComposedChecker().Check(null!), "null");
                    return Task.CompletedTask;
                })
            });
        }

        private static TestCaseDescriptor Lines(string id, string fields, string[] right, string[] wrong)
        {
            return Replies(id, "statedLines: " + fields.Replace("\n", ", ", StringComparison.Ordinal), r => Stated(fields, r), right, wrong);
        }

        private static TestCaseDescriptor Replies(string id, string name, Func<string, bool> check, string[] right, string[] wrong)
        {
            return new TestCaseDescriptor(_Suite, id, name, ct =>
            {
                List<string> bad = right.Where(r => !check(r)).Select(r => "rejected: " + r).Concat(wrong.Where(check).Select(r => "accepted: " + r)).ToList();
                CoreAssert.Equal("", String.Join("\n", bad), id);
                CoreAssert.True(right.Length + wrong.Length >= 12, "twelve replies");
                return Task.CompletedTask;
            });
        }

        private static bool Stated(string fields, string response)
        {
            return Passed(new StatedLinesChecker(), new CheckSpec { Id = "lines", Args = new Dictionary<string, string> { ["fields"] = fields } }, response);
        }

        private static bool Quotes(string response)
        {
            return Passed(new QuotesVerbatimChecker(), new CheckSpec
            {
                Id = "quotes",
                Args = new Dictionary<string, string>
                {
                    ["source"] = "Umbrel Two and Umbrel Edge have the same leader. Ivo Lindqvist leads Umbrel Two.\n\nUmbrel Edge has 18 engineers.",
                    ["needed"] = "Umbrel Two and Umbrel Edge have the same leader.\nIvo Lindqvist leads Umbrel Two."
                }
            }, response);
        }

        private static bool Composed(string response)
        {
            return Passed(new ApiComposedChecker(), new CheckSpec { Id = "api", Args = new Dictionary<string, string> { ["functions"] = "send_message,list_messages,get_message,move_message,mark_read,list_folders", ["needed"] = "list_messages,mark_read" } }, response);
        }

        private static bool Passed(ICaseChecker checker, CheckSpec spec, string response)
        {
            return checker.Check(new CheckerContext { Check = spec, Response = response }).Where(r => r.Required).All(r => r.Status == CheckStatusEnum.Passed);
        }
    }
}
