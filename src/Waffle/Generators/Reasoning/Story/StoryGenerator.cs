namespace Waffle.Generators.Reasoning.Story
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// reasoning.story.changes: a week in a shop told in sentences, with numbers that do not matter, prices that change,
    /// refunds at an earlier price and, at the end, corrections of what was told. The answer is the stock or the money.
    /// The generator plays the events; levels 1 to 5 have 4 to 24 of them.
    /// </summary>
    public class StoryGenerator : ICaseGenerator
    {
        private static readonly string[] _Days = new string[] { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };
        private static readonly int[] _Events = new int[] { 4, 8, 13, 18, 24 };
        private static readonly int[] _Distractors = new int[] { 1, 3, 5, 7, 9 };
        private static readonly string[] _Items = new string[] { "lamp", "kettle", "shawl", "candle", "notebook", "basket", "teapot", "blanket", "umbrella", "puzzle" };
        private static readonly string[] _Others = new string[]
        {
            "The shop next door sells # @s that day.", "# people come in only to look around.", "The bus stops # times in front of the shop.", "A new poster for $# hangs in the window of the bakery across the street.",
            "The walk to the shop takes # minutes.", "# children draw with chalk on the pavement.", "The radio plays the same song # times.", "A customer mentions a @ for $# in another town.", "The helper is # years old today."
        };

        /// <inheritdoc />
        public string Name
        {
            get { return "reasoningStory"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, _Events.Length);
            for (int attempt = 0; attempt < 5000; attempt++)
            {
                CaseInstance? c = Try(context, level);
                if (c != null) return new List<CaseInstance> { c };
            }
            throw new InvalidOperationException("reasoning.story.changes: no story found.");
        }

        private static CaseInstance? Try(GeneratorContext context, int level)
        {
            SeededRandom random = context.Random;
            string person = random.Pick(WordBank.Names);
            string item = random.Pick(_Items);
            int stock = random.Range(30, 80);
            int cash = random.Range(150, 600);
            int price = random.Range(9, 25);
            List<StoryEvent>? events = Events(random, level, new StoryShop(stock, cash, price));
            if (events == null) return null;

            // What the story tells first; the corrections at the end restore the events above.
            List<StoryEvent> told = new List<StoryEvent>(events);
            List<string> corrections = new List<string>();
            int wanted = level > 3 ? level - 2 : 0;
            int lastPart = events.FindLastIndex(e => e.Kind == StoryEventEnum.Part);
            // A correction names the day only, so it must be the one sale or delivery of that day.
            foreach (int i in random.Shuffle(Enumerable.Range(0, events.Count).Where(i => i > lastPart && (events[i].Kind == StoryEventEnum.Sale || events[i].Kind == StoryEventEnum.Delivery) && events.Count(e => e.Day == events[i].Day && e.Kind == events[i].Kind) == 1)).Take(wanted))
            {
                StoryEvent e = events[i];
                int wrong = e.Count + (e.Kind == StoryEventEnum.Sale ? random.Range(2, 6) : 1);
                told[i] = e.With(wrong);
                corrections.Add(e.Kind == StoryEventEnum.Sale ? "on " + _Days[e.Day] + " " + e.Count + " " + item + "s were sold at the normal price, not " + wrong : "on " + _Days[e.Day] + " " + e.Count + " box" + (e.Count == 1 ? "" : "es") + " arrived and " + (e.Count == 1 ? "was" : "were") + " paid, not " + wrong);
            }
            if (corrections.Count != wanted) return null;
            StoryShop end = Play(stock, cash, price, events)!;
            StoryShop? first = Play(stock, cash, price, told);
            if (first == null) return null;

            bool money = level > 1 && random.Next(4) > 0;
            int answer = money ? end.Cash : end.Stock;
            int slip = money ? first.Cash : first.Stock;
            // Without a correction the slip is a sale at the opening price or a forgotten last event.
            if (slip == answer)
            {
                StoryShop before = Play(stock, cash, price, events.Where(e => e.Kind != StoryEventEnum.Price).ToList()) ?? end;
                slip = money ? before.Cash : before.Stock + 1;
            }
            if (slip == answer) slip++;

            List<int> others = random.Sample(Enumerable.Range(0, _Others.Length).ToList(), _Distractors[level - 1]);
            HashSet<int> places = random.Sample(Enumerable.Range(0, told.Count).ToList(), others.Count).ToHashSet();
            StringBuilder sb = new StringBuilder();
            sb.Append(person).Append(" runs a small shop that sells ").Append(item).Append("s. On Monday morning there are ").Append(stock).Append(' ').Append(item).Append("s on the shelf and $").Append(cash).Append(" in the till. ").Append("aeiou".Contains(item[0], StringComparison.Ordinal) ? "An " : "A ").Append(item).Append(" costs customers $").Append(price).Append('.');
            int day = -1;
            int used = 0;
            for (int i = 0; i < told.Count; i++)
            {
                sb.Append(told[i].Day != day ? "\n\n" + _Days[told[i].Day] + ": " : " ");
                day = told[i].Day;
                sb.Append(Tell(told[i], person, item));
                if (places.Contains(i)) sb.Append(' ').Append(_Others[others[used++]].Replace("#", CaseKit.I(random.Range(4, 48)), StringComparison.Ordinal).Replace("@", item, StringComparison.Ordinal));
            }
            if (corrections.Count > 0) sb.Append("\n\nAt the end of the week ").Append(person).Append(" finds ").Append(corrections.Count == 1 ? "a mistake" : "mistakes").Append(" in these notes: ").Append(String.Join("; ", corrections)).Append(". Everything else is right.");
            sb.Append("\n\nAll sales are paid into the till at once, and refunds and deliveries are paid from it. ").Append(money ? "How much money, in dollars, is really in the till at the end?" : "How many " + item + "s are really on the shelf at the end?");
            sb.Append(" Work it out, then give the number on a final line in the form ANSWER: <number>.");

            CaseInstance c = LevelKit.Answered(context, level, sb.ToString(), "The shelf ends with " + end.Stock + " and the till with $" + end.Cash + ".\nANSWER: " + answer, "number", CaseKit.I(answer), null);
            c.Parameters["events"] = CaseKit.I(events.Count);
            c.Parameters["asked"] = money ? "money" : "stock";
            CaseKit.Flaw(CaseKit.Turn(c), LevelKit.Guesser, "ANSWER: " + slip);
            return c;
        }

        private static StoryShop? Play(int stock, int cash, int price, List<StoryEvent> events)
        {
            StoryShop shop = new StoryShop(stock, cash, price);
            return events.All(shop.Apply) ? shop : null;
        }

        private static List<StoryEvent>? Events(SeededRandom random, int level, StoryShop shop)
        {
            int count = _Events[level - 1];
            // The days are drawn first, so that every event knows its day; prices change before anything else on a day.
            List<int> days = Enumerable.Range(0, count).Select(i => random.Next(7)).OrderBy(d => d).ToList();
            int changes = level < 3 ? level - 1 : level < 5 ? 1 : 2;
            List<int> starts = Enumerable.Range(1, count - 1).Where(i => days[i] != days[i - 1]).ToList();
            if (starts.Count < changes) return null;
            HashSet<int> priced = random.Sample(starts, changes).ToHashSet();
            Dictionary<int, int> sales = new Dictionary<int, int>();
            List<StoryEvent> ret = new List<StoryEvent>();
            for (int i = 0; i < count; i++)
            {
                int day = days[i];
                StoryEvent? e = null;
                if (priced.Contains(i)) e = new StoryEvent(StoryEventEnum.Price, day, 0, 0, shop.Price + random.Pick(new int[] { -3, -2, 2, 3, 4 }));
                for (int draw = 0; e == null && draw < 40; draw++) e = Draw(random, level, day, shop, sales);
                if (e == null || !shop.Apply(e)) return null;
                if (e.Kind == StoryEventEnum.Sale) sales[day] = e.Count;
                if (e.Kind == StoryEventEnum.Return) sales.Remove(e.Size);
                ret.Add(e);
            }
            bool changed = level < 2 || ret.FindLastIndex(e => e.Kind == StoryEventEnum.Sale || e.Kind == StoryEventEnum.Reduced || e.Kind == StoryEventEnum.Part) > ret.FindLastIndex(e => e.Kind == StoryEventEnum.Price);
            return changed && (level < 4 || ret.Any(e => e.Kind == StoryEventEnum.Return)) ? ret : null;
        }

        private static StoryEvent? Draw(SeededRandom random, int level, int day, StoryShop shop, Dictionary<int, int> sales)
        {
            int kind = random.Next(level == 1 ? 3 : level == 2 ? 6 : 8);
            switch (kind)
            {
                case 0:
                    int boxes = random.Range(2, 5);
                    int cost = random.Range(20, 60);
                    return boxes * cost > shop.Cash ? null : new StoryEvent(StoryEventEnum.Delivery, day, boxes, random.Range(5, 12), cost);
                case 1:
                case 7:
                    // One sale per day, so that "sold on Tuesday" names one sale.
                    return shop.Stock < 20 || sales.ContainsKey(day) ? null : new StoryEvent(StoryEventEnum.Sale, day, random.Range(6, shop.Stock / 2), 0, 0);
                case 2: return shop.Stock < 6 ? null : new StoryEvent(StoryEventEnum.Broken, day, random.Range(2, 5), 0, 0);
                case 3: return shop.Stock < 12 ? null : new StoryEvent(StoryEventEnum.Reduced, day, random.Range(2, 5), 0, random.Range(2, 5));
                case 4: return shop.Cash < 100 ? null : new StoryEvent(StoryEventEnum.Bill, day, 0, 0, random.Range(15, 90));
                case 5:
                    List<int> parts = new int[] { 2, 3, 4 }.Where(p => shop.Stock >= 12 && shop.Stock % p == 0).ToList();
                    return parts.Count < 1 ? null : new StoryEvent(StoryEventEnum.Part, day, 0, random.Pick(parts), 0);
                default:
                    List<int> earlier = sales.Where(s => s.Key < day).Select(s => s.Key).OrderBy(d => d).ToList();
                    return earlier.Count < 1 ? null : new StoryEvent(StoryEventEnum.Return, day, random.Range(2, 4), random.Pick(earlier), 0);
            }
        }

        private static string Tell(StoryEvent e, string person, string item)
        {
            string many = e.Count + " " + item + "s";
            switch (e.Kind)
            {
                case StoryEventEnum.Delivery: return e.Count + " boxes with " + e.Size + " " + item + "s each arrive, and " + person + " pays $" + e.Money + " for each box.";
                case StoryEventEnum.Sale: return many + " are sold at the normal price.";
                case StoryEventEnum.Reduced: return many + " with a scratch are sold for $" + e.Money + " less than the normal price each.";
                case StoryEventEnum.Part: return (e.Size == 2 ? "Half" : e.Size == 3 ? "A third" : "A quarter") + " of the " + item + "s that are on the shelf at this moment are bought by a hotel at the normal price.";
                case StoryEventEnum.Price: return "From now on the normal price of " + (item[0] == 'u' ? "an " : "a ") + item + " is $" + e.Money + ".";
                case StoryEventEnum.Return: return many + " that were sold at the normal price on " + _Days[e.Size] + " are brought back; " + person + " refunds what was paid for them and puts them back on the shelf.";
                case StoryEventEnum.Broken: return many + " fall down and are thrown away.";
                default: return person + " pays a bill of $" + e.Money + " from the till.";
            }
        }
    }
}
