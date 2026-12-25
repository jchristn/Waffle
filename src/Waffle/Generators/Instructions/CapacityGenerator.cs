namespace Waffle.Generators.Instructions
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Text;

    /// <summary>
    /// instructions.capacity: a memo-writing task with 5, 10, 20 and 40 checkable rules drawn from a rule bank (one
    /// case per count, nested: the 10 rules include the 5). Each rule is one required constraints check, and the
    /// rule count is the curve parameter, so the report shows compliance by rule count and the knee.
    /// </summary>
    public class CapacityGenerator : ICaseGenerator
    {
        /// <summary>
        /// Known-flaw model that follows only the first rules.
        /// </summary>
        public const string ForgetterModel = "Forgetter";

        /// <summary>
        /// How many rules the Forgetter model follows.
        /// </summary>
        public const int ForgetterRules = 10;

        private static readonly IReadOnlyList<string> _Required = new List<string>
        {
            "lantern", "harbor", "compass", "orchard", "pebble", "granite", "meadow", "falcon", "ribbon", "thimble", "walrus", "saffron",
            "trellis", "beacon", "quill", "satchel", "juniper", "anvil", "kestrel", "marmalade", "pelican", "tundra", "velvet", "wicker",
            "yarrow", "zephyr", "bramble", "cobalt", "driftwood", "ember", "fjord", "gazebo"
        };

        private static readonly IReadOnlyList<string> _Forbidden = new List<string> { "very", "really", "basically", "actually", "literally", "totally", "definitely", "simply" };

        private static readonly IReadOnlyList<string> _Codes = new List<string> { "KESTREL-BLUE", "ORCHID-NINE", "SLATE-FOX", "AMBER-OWL" };

        /// <inheritdoc />
        public string Name
        {
            get { return "instructionsCapacity"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            List<int> counts = context.GetIntList("ruleCounts", new List<int> { 5, 10, 20, 40 });
            List<CapacityRule> bank = Bank(context);
            int max = counts.Max();
            if (max > bank.Count) throw new ArgumentException("instructions.capacity: at most " + bank.Count + " rules are available.");
            List<CapacityRule> rules = context.Random.Shuffle(bank).Take(max).ToList();

            List<CaseInstance> ret = new List<CaseInstance>();
            foreach (int k in counts)
            {
                List<CapacityRule> active = rules.Take(k).ToList();
                StringBuilder prompt = new StringBuilder();
                prompt.Append("Write a short memo to your team about moving to a new office next month. Follow every rule below; each one is checked.\n\nRules:\n");
                for (int i = 0; i < active.Count; i++) prompt.Append(i + 1).Append(". ").Append(active[i].Text).Append('\n');
                prompt.Append("\nReply with the memo only.");

                CaseInstance c = CaseKit.Single(context, "r" + k.ToString("00", System.Globalization.CultureInfo.InvariantCulture), null, prompt.ToString(), Compose(active, active.Count));
                c.Parameters["rules"] = CaseKit.I(k);
                c.CurveParameter = "rules";
                List<CheckSpec> checks = new List<CheckSpec>();
                for (int i = 0; i < active.Count; i++)
                {
                    CheckSpec spec = Clone(active[i].Check);
                    spec.Id = "rule-" + (i + 1).ToString("00", System.Globalization.CultureInfo.InvariantCulture);
                    checks.Add(spec);
                }
                c.Graders.Add(new GraderSpec { Type = "constraints", Checks = checks });
                CaseKit.Flaw(CaseKit.Turn(c), ForgetterModel, Compose(active, ForgetterRules));
                ret.Add(c);
            }
            return ret;
        }

        /// <summary>
        /// Build a memo that satisfies the first followed rules and breaks the rest.
        /// </summary>
        /// <param name="rules">Rules in prompt order.</param>
        /// <param name="followed">How many leading rules to satisfy.</param>
        /// <returns>Memo text.</returns>
        public static string Compose(List<CapacityRule> rules, int followed)
        {
            Guard.NoNulls(rules, nameof(rules));
            string first = "Office move update";
            string last = "";
            List<string> body = new List<string> { "Here is the plan for the move next month." };
            List<string> headings = new List<string>();
            for (int i = 0; i < rules.Count; i++)
            {
                CapacityRule r = rules[i];
                string text = i < Math.Clamp(followed, 0, rules.Count) ? r.Satisfy : r.Violate;
                if (String.IsNullOrEmpty(text)) continue;
                switch (r.Slot)
                {
                    case "start": first = text; break;
                    case "end": last = text; break;
                    case "heading": headings.Add(text); break;
                    default: body.Add(text); break;
                }
            }
            body.Add("Please ask me if anything is unclear.");
            StringBuilder sb = new StringBuilder();
            sb.Append(first).Append("\n\n");
            foreach (string h in headings) sb.Append(h).Append("\n\n");
            sb.Append(String.Join(" ", body));
            if (last.Length > 0) sb.Append("\n\n").Append(last);
            return sb.ToString();
        }

        private static List<CapacityRule> Bank(GeneratorContext context)
        {
            List<CapacityRule> bank = new List<CapacityRule>();
            foreach (string w in _Required)
                bank.Add(new CapacityRule { Text = "Use the word \"" + w + "\" at least once.", Check = new CheckSpec { Rule = "requiredWord", Value = w }, Satisfy = "We will bring the " + w + " along." });
            foreach (string w in _Forbidden)
                bank.Add(new CapacityRule { Text = "Do not use the word \"" + w + "\".", Check = new CheckSpec { Rule = "forbiddenWord", Value = w }, Violate = "This is " + w + " important." });
            List<int> numbers = context.Random.Sample(Enumerable.Range(100, 900).ToList(), 3);
            foreach (int n in numbers)
                bank.Add(new CapacityRule { Text = "Mention the number " + n + ".", Check = new CheckSpec { Rule = "includesNumber", Number = n }, Satisfy = "Room " + n + " is booked for us." });
            foreach (string code in context.Random.Sample(_Codes, 2))
                bank.Add(new CapacityRule { Text = "Include the reference code " + code + " exactly as written.", Check = new CheckSpec { Rule = "requiredPhrase", Value = code }, Satisfy = "Reference: " + code + "." });
            bank.Add(new CapacityRule { Text = "Do not use exclamation marks.", Check = new CheckSpec { Rule = "noExclamation" }, Violate = "Thanks!" });
            bank.Add(new CapacityRule { Text = "Do not use em dashes.", Check = new CheckSpec { Rule = "noEmDash" }, Violate = "Plans can change \u2014 often." });
            bank.Add(new CapacityRule { Text = "Start the memo with the word MEMO: on the first line.", Check = new CheckSpec { Rule = "startsWith", Value = "MEMO:" }, Slot = "start", Satisfy = "MEMO: Office move update" });
            bank.Add(new CapacityRule { Text = "End the memo with the exact sentence: End of memo.", Check = new CheckSpec { Rule = "endsWith", Value = "End of memo." }, Slot = "end", Satisfy = "End of memo.", Violate = "Talk soon." });
            bank.Add(new CapacityRule { Text = "Include a Markdown heading (##) named Details.", Check = new CheckSpec { Rule = "requiredHeading", Values = new List<string> { "Details" } }, Slot = "heading", Satisfy = "## Details" });
            return bank;
        }

        private static CheckSpec Clone(CheckSpec s)
        {
            return new CheckSpec { Rule = s.Rule, Value = s.Value, Values = s.Values == null ? null : new List<string>(s.Values), Number = s.Number };
        }
    }
}
