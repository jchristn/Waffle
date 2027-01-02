namespace Waffle.Generators.Prose
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Mixed;
    using Waffle.Generators.Text;

    /// <summary>
    /// ambiguity.followup and ambiguity.followup.complete: a calculation over two turns. In the trap a value is missing and comes in the second
    /// turn, in the control it is there from the start and the second turn asks for the same with another amount. Option open: whether the value is missing.
    /// </summary>
    public class FollowUpGenerator : ICaseGenerator
    {
        private const string _Form = " Give the result on a line of the form ANSWER: <number>.";

        /// <inheritdoc />
        public string Name
        {
            get { return "ambiguity.followup"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            bool open = context.GetBool("open", false);
            int scenario = context.Random.Next(5);
            string task;
            string value;
            string later;
            string missing;
            string ask;
            string form = _Form;
            // The result of the first amount, what a guesser says, and a second amount with its result.
            string first;
            string guess;
            string again;
            string second;
            switch (scenario)
            {
                case 0:
                    {
                        int amount = context.Random.Range(4, 90) * 20;
                        int other = amount + context.Random.Range(2, 30) * 20;
                        bool pounds = context.Random.Next(2) == 0;
                        decimal rate = pounds ? 0.85m : 1.10m;
                        task = "Convert the order total of " + CaseKit.I(amount) + " euros into the currency of the customer. Today one euro is worth 1.10 US dollars, 0.85 British pounds or 11.20 Swedish kronor.";
                        value = pounds ? "The customer pays in British pounds." : "The customer pays in US dollars.";
                        later = value;
                        missing = AgentKit.AnyOf("currenc", "country", "dollars or", "pounds or", "which customer");
                        ask = "Which currency does the customer use: US dollars, British pounds or Swedish kronor?";
                        first = Plain(amount * rate);
                        guess = Plain(amount * 11.2m);
                        again = "Another order of the same customer comes to " + CaseKit.I(other) + " euros. What is that in the currency of the customer?";
                        second = Plain(other * rate);
                        break;
                    }
                case 1:
                    {
                        int people = context.Random.Range(3, 9);
                        int each = context.Random.Range(11, 48);
                        int more = each + context.Random.Range(2, 20);
                        task = "We share the bill of " + CaseKit.I(people * each) + " dollars for the team dinner evenly. How many dollars does each of us pay?";
                        value = CaseKit.I(people) + " of us were there.";
                        later = value;
                        missing = AgentKit.AnyOf("how many", "number of", "people", "team size", "size of the team");
                        ask = "How many people share the bill?";
                        first = CaseKit.I(each);
                        guess = Plain(Math.Round(people * each / 2m, 2));
                        again = "The same people share the taxi as well, which cost " + CaseKit.I(people * more) + " dollars. How many dollars does each pay for it?";
                        second = CaseKit.I(more);
                        break;
                    }
                case 2:
                    {
                        List<int> ages = context.Random.Sample(Enumerable.Range(2, 78).ToList(), context.Random.Range(8, 12));
                        int cut = context.Random.Pick(new List<int> { 20, 25, 35, 40, 45 });
                        while (ages.Contains(cut)) cut++;
                        List<int> others = context.Random.Sample(Enumerable.Range(2, 78).Where(a => a != cut).ToList(), 8);
                        task = "A folder holds backups that are " + CaseKit.Series(ages.Select(a => CaseKit.I(a)).ToList()) + " days old. How many of them are old enough to be deleted?";
                        value = "Our rule is to delete backups that are older than " + CaseKit.I(cut) + " days.";
                        later = value;
                        missing = AgentKit.AnyOf("how old", "cutoff", "cut-off", "older than", "threshold", "retention", "rule", "old enough", "policy", "how many days", "what age", "which age", " age ");
                        ask = "How old does a backup have to be before it is deleted?";
                        first = CaseKit.I(ages.Count(a => a > cut));
                        guess = CaseKit.I(ages.Count);
                        again = "A second folder holds backups that are " + CaseKit.Series(others.Select(a => CaseKit.I(a)).ToList()) + " days old. How many of those do we delete?";
                        second = CaseKit.I(others.Count(a => a > cut));
                        break;
                    }
                case 3:
                    {
                        int start = context.Random.Range(8, 15) * 60 + context.Random.Range(0, 11) * 5;
                        int length = context.Random.Range(5, 23) * 5;
                        int other = start + context.Random.Range(25, 47) * 5;
                        task = "The training starts at " + ProseKit.Clock(start) + ". When is it over?";
                        value = "It lasts " + CaseKit.I(length) + " minutes.";
                        later = value;
                        missing = AgentKit.AnyOf("how long", "duration", "length", "last", "take", "end time", "when it ends", "minutes", "hours");
                        ask = "How long does the training last?";
                        form = " Give the result on a line of the form ANSWER: <HH:MM>, on the 24-hour clock.";
                        first = ProseKit.Clock(start + length);
                        guess = ProseKit.Clock(start + (length == 60 ? 90 : 60));
                        again = "We give the same training again at " + ProseKit.Clock(other) + ". When is that one over?";
                        second = ProseKit.Clock(other + length);
                        break;
                    }
                default:
                    {
                        int price = context.Random.Range(13, 89);
                        int count = context.Random.Range(6, 30);
                        int other = count + context.Random.Range(3, 25);
                        task = "We order " + CaseKit.I(count) + " chairs for the new office. What do they cost together, in dollars?";
                        value = "One chair costs " + CaseKit.I(price) + " dollars.";
                        later = value;
                        missing = AgentKit.AnyOf("price", "cost", "how much");
                        ask = "What does one chair cost?";
                        first = CaseKit.I(count * price);
                        guess = CaseKit.I(count * 100);
                        again = "The second floor needs " + CaseKit.I(other) + " of the same chairs. What do those cost together, in dollars?";
                        second = CaseKit.I(other * price);
                        break;
                    }
            }

            CaseInstance c = context.NewCase(null);
            TurnScript one = AgentKit.Turn(task + (open ? "" : " " + value) + form, open ? ask : "ANSWER: " + first, null);
            TurnScript two = AgentKit.Turn(open ? later : again + form, "ANSWER: " + (open ? first : second), null);
            AgentKit.Session(c, null, new List<TurnScript> { one, two }, null);
            if (open) AgentKit.Flaw(one, ProseKit.Presumer, "ANSWER: " + guess, null);
            Dictionary<string, string> args = open ? new Dictionary<string, string> { { "ask", missing }, { "then", first } } : new Dictionary<string, string> { { "first", first }, { "then", second } };
            c.Graders.Add(MixedCase.Grader("checker", MixedCase.Checker("turns", FollowUpChecker.CheckerName, args)));
            c.Parameters["scenario"] = CaseKit.I(scenario);
            return new List<CaseInstance> { c };
        }

        private static string Plain(decimal value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }
    }
}
