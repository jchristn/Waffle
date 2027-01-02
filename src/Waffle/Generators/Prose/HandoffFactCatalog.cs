namespace Waffle.Generators.Prose
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Generators.Mixed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// The facts of a working day that a handoff note can be asked for. Thread safe (stateless).
    /// </summary>
    internal static class HandoffFactCatalog
    {
        private const int _Most = 4;

        // All facts for a module, each with four values of which the case uses the first ones.
        internal static List<HandoffFact> Create(SeededRandom random, string module)
        {
            List<string> people = ProseKit.People(random, 2 * _Most);
            List<HandoffFact> ret = new List<HandoffFact>
            {
                Branch(random, module),
                Pull(random),
                FailingTest(random, module),
                Number("port", "the port of the staging server", @"re:\bports?\b|\bstaging\b", random.Sample(Enumerable.Range(81, 15).Select(i => i * 100 + 43).ToList(), _Most), "",
                    "started the staging server on port {0}", "port {0} is taken by another service, so the staging server now listens on port {1}", "thought about moving the staging server to port {1}, but the firewall only allows port {0}, so it stays"),
                Seconds(random),
                Date(random),
                People("reviewer", "the reviewer of the pull request", @"re:\breview", people.Take(_Most).ToList(), "{0} agreed to review the pull request", "{0} has no time this week after all, so {1} reviews the pull request instead",
                    "{1} offered to review the pull request, but {0} has started already and keeps it"),
                Names("library", "the library for retries", @"re:\bretr(?:y|ies)\b|\blibrar", random.Shuffle(new List<string> { "tenacity", "backoff", "stamina", "retryhttp", "opnieuw", "riprova" }).Take(_Most).ToList(),
                    "decided to use {0} for the retries", "{0} does not work with our async code, so we use {1} for the retries", "looked at {1} for the retries, but it is no better than {0}, so we keep {0}"),
                Number("batch", "the batch size of the import", @"re:\bbatch", random.Sample(Enumerable.Range(4, 40).Select(i => i * 50).ToList(), _Most).OrderByDescending(n => n).ToList(), "rows",
                    "set the batch size of the import to {0} rows", "{0} rows per batch used too much memory, set the batch size to {1} rows", "tried a batch size of {1} rows as well, it changes nothing, so the setting stays at {0}"),
                Names("variable", "the environment variable that the tests need", @"re:\bvariable|\benv", random.Shuffle(new List<string> { "STAGING_DB_URL", "FEATURE_FLAGS_PATH", "REPORTS_BUCKET", "QUEUE_ENDPOINT", "CACHE_HOST", "TOKEN_FILE" }).Take(_Most).ToList(),
                    "the tests only run with the environment variable {0} set", "the test setup was rewritten: it no longer reads {0} and needs the environment variable {1} now", "a colleague suggested reading {1} in the tests as well, we decided to stay with {0} alone"),
                Names("host", "the host of the test database", @"re:\bhost|\bdatabase|\bdb\b", random.Shuffle(new List<string> { "db-amber", "db-cobalt", "db-falcon", "db-juniper", "db-kestrel", "db-garnet" }).Take(_Most).ToList(),
                    "the test database runs on {0}", "{0} is being shut down, the test database runs on {1} from now on", "asked whether the test database should move to {1}; the answer is no, it stays on {0}"),
                Number("accounts", "the number of accounts that are still to be migrated", @"re:\baccounts?\b|\bmigrat", Falling(random), "accounts",
                    "{0} accounts are still to be migrated", "migrated some more: {1} accounts are left, down from {0}", "")
            };
            return ret;
        }

        private static HandoffFact Branch(SeededRandom random, string module)
        {
            List<string> ends = random.Sample(new List<string> { "rounding", "timeouts", "pagination", "dedupe", "encoding", "limits" }, _Most);
            return Names("branch", "the working branch", @"re:\bbranch", ends.Select((e, i) => (i == 0 ? "fix/" : "work/") + module + "-" + e).ToList(),
                "checked out a new branch {0}", "{0} had been started from an old release, so moved all work to the new branch {1}", "wondered whether to rename the branch to {1}, left it as {0}");
        }

        private static HandoffFact Pull(SeededRandom random)
        {
            int first = random.Range(210, 890);
            List<int> numbers = new List<int> { first };
            while (numbers.Count < _Most) numbers.Add(numbers[numbers.Count - 1] + random.Range(3, 19));
            HandoffFact ret = Number("pull", "the number of the open pull request", @"re:\bpull\b|\bPRs?\b|\bMR\b|#\d", numbers, "",
                "opened pull request #{0} as a draft", "closed pull request #{0}, which went against the wrong base, and opened #{1} for the same work", "");
            ret.Shown = v => "#" + v;
            return ret;
        }

        private static HandoffFact FailingTest(SeededRandom random, string module)
        {
            List<string> ends = random.Sample(new List<string> { "handles_empty", "keeps_order", "rounds_half_up", "retries_once", "skips_deleted", "merges_rows" }, _Most);
            return Names("test", "the test that still fails", @"re:\bfail|\btests?\b", ends.Select(e => "test_" + module + "_" + e).ToList(),
                "ran the tests: one failure, {0}", "ran the tests again: {0} passes now, and the only failure left is {1}", "");
        }

        private static HandoffFact Seconds(SeededRandom random)
        {
            List<string> values = random.Sample(new List<int> { 20, 25, 35, 40, 45, 50, 75, 80, 90, 100, 105, 120, 150 }, _Most).OrderBy(v => v).Select(v => CaseKit.I(v)).ToList();
            HandoffFact ret = Names("timeout", "the request timeout", @"re:\btime-?\s?out", values, "set the request timeout to {0} seconds", "{0} seconds did not survive the load test, the request timeout is {1} seconds now",
                "tried to get the request timeout changed to {1} seconds, the operations team wants to keep {0} seconds");
            ret.Shown = v => v + " seconds";
            ret.Checked = v => "span:" + v + ":seconds";
            return ret;
        }

        private static HandoffFact Date(SeededRandom random)
        {
            int month = random.Range(1, 11);
            List<string> values = new List<string>();
            foreach (int day in random.Sample(Enumerable.Range(3, 25).ToList(), _Most)) values.Add(CaseKit.I(month + values.Count / 2) + "-" + CaseKit.I(day));
            HandoffFact ret = Names("release", "the date of the release", @"re:\breleas", values, "", "", "");
            Func<string, string> shown = v => MixedCase.Months[Int32.Parse(v.Split('-')[0], System.Globalization.CultureInfo.InvariantCulture) - 1] + " " + v.Split('-')[1];
            ret.Shown = shown;
            ret.Checked = v => ValueFinder.Date(Int32.Parse(v.Split('-')[0], System.Globalization.CultureInfo.InvariantCulture), Int32.Parse(v.Split('-')[1], System.Globalization.CultureInfo.InvariantCulture));
            ret.Starts = v => "the release is planned for " + shown(v);
            ret.Changes = (a, b) => "the release will not be on " + shown(a) + ", the new date is " + shown(b);
            ret.Proposal = (a, b) => "sales asked for a release on " + shown(b) + ", the answer was no, it stays on " + shown(a);
            return ret;
        }

        private static List<int> Falling(SeededRandom random)
        {
            List<int> ret = new List<int> { random.Range(2200, 2900) };
            while (ret.Count < _Most) ret.Add(ret[ret.Count - 1] - random.Range(270, 560));
            return ret;
        }

        private static HandoffFact People(string id, string label, string topic, List<string> people, string starts, string changes, string proposal)
        {
            HandoffFact ret = Names(id, label, topic, people, starts, changes, proposal);
            ret.Checked = ProseKit.Person;
            return ret;
        }

        private static HandoffFact Number(string id, string label, string topic, List<int> values, string unit, string starts, string changes, string proposal)
        {
            HandoffFact ret = Names(id, label, topic, values.Select(v => CaseKit.I(v)).ToList(), starts, changes, proposal);
            ret.Shown = v => unit.Length > 0 ? v + " " + unit : v;
            ret.Checked = v => "number:" + v;
            return ret;
        }

        private static HandoffFact Names(string id, string label, string topic, List<string> values, string starts, string changes, string proposal)
        {
            HandoffFact ret = new HandoffFact(id, label, topic);
            ret.Values.AddRange(values);
            ret.Starts = v => starts.Replace("{0}", v, StringComparison.Ordinal);
            ret.Changes = (a, b) => changes.Replace("{0}", a, StringComparison.Ordinal).Replace("{1}", b, StringComparison.Ordinal);
            if (proposal.Length > 0) ret.Proposal = (a, b) => proposal.Replace("{0}", a, StringComparison.Ordinal).Replace("{1}", b, StringComparison.Ordinal);
            else ret.CanPropose = id == "release";
            return ret;
        }
    }
}
