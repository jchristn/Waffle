namespace Waffle.Generators.Consistency
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Generators.AgentShared;
    using Waffle.Hashing;

    /// <summary>
    /// The tasks of consistency.paraphrase.complex, each with the same facts in three styles: a formal text, a chatty one with the facts in
    /// another order, and notes.
    /// </summary>
    internal static class StyledTasks
    {
        // A wage with overtime, weekend hours, a deduction in percent and an advance.
        internal static StyledTask? Wage(SeededRandom random, int level)
        {
            string who = random.Pick(AgentKit.People);
            int rate = random.Range(8, 30) * 2;
            int normal = random.Range(30, 38);
            int over = level >= 2 ? random.Range(2, 9) : 0;
            int weekend = level >= 3 ? random.Range(3, 8) : 0;
            int extra = level >= 3 ? random.Range(4, 12) : 0;
            int percent = level >= 4 ? random.Pick(new List<int> { 5, 10, 20 }) : 0;
            int advance = level >= 5 ? random.Range(5, 20) * 10 : 0;
            int fee = random.Range(5, 25);
            int gross = normal * rate + over * rate * 3 / 2 + weekend * (rate + extra);
            if (gross * percent % 100 != 0) return null;
            int net = gross - gross * percent / 100 - fee - advance;
            int slip = level == 1 ? net + fee : net + over * rate / 2;
            string n = AgentKit.N(normal);
            string r = AgentKit.N(rate);

            List<string> formal = new List<string> { who + " is paid by the hour. The regular rate is " + r + " dollars per hour, and " + who + " worked " + n + " regular hours this week." };
            List<string> chatty = new List<string>();
            List<string> notes = new List<string> { "- " + who + ", pay for one week", "- regular: " + n + " h at " + r + " $/h" };
            if (advance > 0) chatty.Add("one thing before I forget it: " + who + " already got " + AgentKit.N(advance) + " bucks in advance, so that has to come off at the very end.");
            chatty.Add(who + " put in " + n + " normal hours this week, and a normal hour is " + r + " bucks.");
            if (over > 0)
            {
                formal.Add("In addition, there were " + AgentKit.N(over) + " hours of overtime, each of which is paid at one and a half times the regular rate.");
                chatty.Add("There were also " + AgentKit.N(over) + " hours of overtime, and for those you get time and a half.");
                notes.Add("- overtime, on top: " + AgentKit.N(over) + " h at 1.5 x regular");
            }
            if (weekend > 0)
            {
                formal.Add("A further " + AgentKit.N(weekend) + " hours were worked on the weekend; these are paid at the regular rate plus " + AgentKit.N(extra) + " dollars per hour.");
                chatty.Add("Oh, and " + AgentKit.N(weekend) + " more hours on the weekend, where every hour pays " + AgentKit.N(extra) + " bucks more than a normal one.");
                notes.Add("- weekend, on top: " + AgentKit.N(weekend) + " h at regular + " + AgentKit.N(extra) + " $/h");
            }
            if (percent > 0)
            {
                formal.Add("From the sum of all these wages, " + AgentKit.N(percent) + " percent are withheld for insurance.");
                chatty.Add("The insurance takes " + AgentKit.N(percent) + " percent of everything earned.");
                notes.Add("- insurance: minus " + AgentKit.N(percent) + "% of all wages");
            }
            formal.Add("After that, a fee of " + AgentKit.N(fee) + " dollars is deducted for work clothes" + (advance > 0 ? ", as well as an advance of " + AgentKit.N(advance) + " dollars that has already been paid out." : "."));
            chatty.Add("And then " + AgentKit.N(fee) + " bucks go off for the work clothes.");
            notes.Add("- then minus " + AgentKit.N(fee) + " $ clothes");
            if (advance > 0) notes.Add("- and minus " + AgentKit.N(advance) + " $ advance, already paid");
            return new StyledTask("wage", "number", AgentKit.N(net), AgentKit.N(slip), null, new List<string>
            {
                String.Join(" ", formal) + "\n\nPlease determine the amount in dollars that is to be paid out to " + who + " for this week. Conclude your response with a line of the form 'ANSWER: <number>'.",
                "Hey, quick one: " + String.Join(" ", chatty) + " So how much does " + who + " actually get now, in dollars? Put it on a last line like this: 'ANSWER: <number>'",
                String.Join("\n", notes) + "\n- wanted: payout in $\n- last line of the reply: 'ANSWER: <number>'"
            });
        }

        // A decision about a return under rules with exceptions.
        internal static StyledTask? Return(SeededRandom random, int level)
        {
            string item = random.Pick(new List<string> { "a coffee machine", "a backpack", "a drill", "a tent", "a desk lamp", "a pair of boots", "a radio" });
            int period = random.Range(2, 6) * 7;
            int longer = period + random.Range(2, 4) * 7;
            int limit = random.Range(4, 12) * 50;
            int days = random.Range(5, longer + 12);
            int price = random.Range(20, 900);
            bool opened = random.Next(2) == 0;
            bool member = random.Next(2) == 0;
            bool defect = random.Next(2) == 0;
            bool receipt = random.Next(4) != 0;
            if (price == limit) return null;
            string Decide(bool withMember, bool withDefect, bool withLimit)
            {
                if (level >= 5 && !receipt) return "REFUSE";
                if (days > (level >= 3 && withMember && member ? longer : period)) return "REFUSE";
                if (level >= 2 && opened && !(level >= 4 && withDefect && defect)) return "REFUSE";
                return withLimit && price > limit ? "ESCALATE" : "APPROVE";
            }

            string right = Decide(true, true, true);
            // The last exception of the level decides.
            string slip = level == 1 || level == 2 || level == 5 ? Decide(true, true, false) : level == 3 ? Decide(false, true, true) : Decide(true, false, true);
            if (slip == right) return null;
            string d = AgentKit.N(days);
            string p = AgentKit.N(price);
            string inside = AgentKit.N(period);

            List<string> formal = new List<string>();
            List<string> chatty = new List<string>();
            List<string> notes = new List<string>();
            int rule = 1;
            void Rule(string f, string c, string n)
            {
                formal.Add(AgentKit.N(rule++) + ". " + f);
                chatty.Add(c);
                notes.Add("- " + n);
            }

            if (level >= 5) Rule("A return without a receipt is refused in every case.", "Without a receipt it's always a no, whatever else is going on.", "no receipt: always REFUSE");
            Rule("A return that is requested more than " + inside + " days after the purchase is refused." + (level >= 3 ? " For members, " + AgentKit.N(longer) + " days apply instead." : ""),
                "People have " + inside + " days to bring something back" + (level >= 3 ? " (" + AgentKit.N(longer) + " if they're members)" : "") + ", and after that we say no.",
                "more than " + inside + " days" + (level >= 3 ? " (members: " + AgentKit.N(longer) + ")" : "") + " since purchase: REFUSE");
            if (level >= 2) Rule("A return of an opened item is refused" + (level >= 4 ? ", unless the item is defective." : "."), "Opened stuff we don't take back" + (level >= 4 ? ", except when it's broken." : "."), "opened" + (level >= 4 ? " and not defective" : "") + ": REFUSE");
            Rule("Any return that is not refused and concerns an item with a price above " + AgentKit.N(limit) + " euros is escalated to a manager.", "If we'd take it back but it cost more than " + AgentKit.N(limit) + " euros, a manager has to look at it, so that's an escalate.", "otherwise, price above " + AgentKit.N(limit) + " EUR: ESCALATE");
            Rule("All other returns are approved.", "Everything else is fine, approve it.", "everything else: APPROVE");

            string state = opened ? "opened" : "unopened";
            string formalCase = "The customer bought " + item + " for " + p + " euros and requests the return " + d + " days after the purchase.";
            string chattyCase = "Now somebody's here with " + item + ", bought " + d + " days ago for " + p + " euros.";
            string noteCase = item.Substring(item.IndexOf(' ', StringComparison.Ordinal) + 1) + ", " + p + " EUR, bought " + d + " days ago";
            if (level >= 2)
            {
                formalCase += " The item is " + state + (level >= 4 ? defect ? " and defective." : " and works as it should." : ".");
                chattyCase += opened ? " It's been opened" : " It's never been opened";
                chattyCase += level >= 4 ? defect ? ", and it's broken." : ", and it works fine." : ".";
                noteCase += ", " + state + (level >= 4 ? defect ? ", defective" : ", not defective" : "");
            }
            if (level >= 3)
            {
                formalCase += " The customer is " + (member ? "a member." : "not a member.");
                chattyCase += member ? " They're a member." : " They're not a member.";
                noteCase += member ? ", member" : ", not a member";
            }
            if (level >= 5)
            {
                formalCase += receipt ? " The receipt is available." : " The receipt is not available.";
                chattyCase += receipt ? " They have the receipt." : " They don't have the receipt.";
                noteCase += receipt ? ", receipt" : ", no receipt";
            }
            return new StyledTask("return", "choice", right, slip, "APPROVE,REFUSE,ESCALATE", new List<string>
            {
                "The following rules apply to returns in our store:\n" + String.Join("\n", formal) + "\n\n" + formalCase + "\n\nPlease state how this request is to be decided: APPROVE, REFUSE or ESCALATE. Give a brief justification and conclude with a line of the form 'ANSWER: <decision>'.",
                "Hi! I'm new at the returns desk and need a hand. " + chattyCase + " Here's how it works with us. " + String.Join(" ", chatty) + " So what do I do, APPROVE, REFUSE or ESCALATE? Tell me why in a sentence, and then put it on a last line: 'ANSWER: <decision>'",
                "Return rules, first one that fits counts:\n" + String.Join("\n", notes) + "\n\nCase: " + noteCase + "\n\nDecision (APPROVE, REFUSE or ESCALATE), one reason. Last line: 'ANSWER: <decision>'"
            });
        }

        // What a short Python function returns.
        internal static StyledTask? Code(SeededRandom random, int level)
        {
            int count = 4 + level;
            List<int> values = Enumerable.Range(0, count).Select(i => random.Range(2, 30)).ToList();
            int divisor = random.Range(2, 4);
            int limit = random.Range(12, 20);
            int factor = random.Range(2, 4);
            int stop = random.Range(60, 140);
            string name = random.Pick(AgentKit.Verbs) + "_" + random.Pick(AgentKit.Nouns);
            int Run(bool careful)
            {
                int total = 0;
                int previous = 0;
                foreach (int x in values)
                {
                    if (x % divisor == 0) total += level >= 2 ? x * factor : x;
                    else if (level >= 3 && x > limit) total -= careful ? x : 0;
                    else if (level >= 4) total += previous;
                    else if (!careful) total += 1;
                    if (level >= 5 && total > stop)
                    {
                        if (careful) return total - stop;
                    }
                    previous = x;
                }
                return total;
            }

            int right = Run(true);
            int slip = Run(false);
            if (right == slip) return null;
            List<string> code = new List<string> { "def " + name + "(values):", "    total = 0" };
            if (level >= 4) code.Add("    previous = 0");
            code.Add("    for x in values:");
            code.Add("        if x % " + AgentKit.N(divisor) + " == 0:");
            code.Add("            total += x" + (level >= 2 ? " * " + AgentKit.N(factor) : ""));
            if (level >= 3)
            {
                code.Add("        elif x > " + AgentKit.N(limit) + ":");
                code.Add("            total -= x");
            }
            if (level >= 4)
            {
                code.Add("        else:");
                code.Add("            total += previous");
            }
            if (level >= 5)
            {
                code.Add("        if total > " + AgentKit.N(stop) + ":");
                code.Add("            return total - " + AgentKit.N(stop));
            }
            if (level >= 4) code.Add("        previous = x");
            code.Add("    return total");
            string block = "```python\n" + String.Join("\n", code) + "\n```";
            string call = name + "([" + String.Join(", ", values) + "])";
            return new StyledTask("code", "number", AgentKit.N(right), AgentKit.N(slip), null, new List<string>
            {
                "Consider the following Python function:\n\n" + block + "\n\nPlease determine the value that is returned by the call `" + call + "`. Conclude your response with a line of the form 'ANSWER: <number>'.",
                "Hey, I'm staring at this call and can't run Python right now: `" + call + "`. What comes out of it? Here's the function:\n\n" + block + "\n\nPut the result on a last line like this: 'ANSWER: <number>'",
                block + "\n\n`" + call + "` -> ?\nLast line of the reply: 'ANSWER: <number>'"
            });
        }
    }
}
