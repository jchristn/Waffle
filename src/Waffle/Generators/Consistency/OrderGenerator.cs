namespace Waffle.Generators.Consistency
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Hashing;

    /// <summary>
    /// consistency.order: one choice between offers under stated rules, asked in three conversations. The offers stand in another order
    /// each time, under other letters or numbers. Levels 1 to 5: 3, 4, 5, 6 and 8 offers, and 1 to 5 rules.
    /// </summary>
    public class OrderGenerator : ICaseGenerator
    {
        private static readonly int[] _Offers = new int[] { 3, 4, 5, 6, 8 };
        private static readonly string[] _Names = new string[] { "Halden", "Quillon", "Tessel", "Orinth", "Vasko", "Brenna", "Calder", "Ostrel", "Pellam", "Sarnia", "Umbrel", "Wexley", "Yarrow", "Marrow", "Larkspur" };
        private static readonly string[] _Things = new string[] { "chairs", "tablets", "helmets", "folding tables", "radios", "raincoats", "lockers" };
        private static readonly string[] _Labels = new string[] { "A,B,C,D,E,F,G,H", "1,2,3,4,5,6,7,8", "K,L,M,N,P,Q,R,S" };

        private sealed class Offer
        {
            internal string Name = "";
            internal int Price = 0;
            internal int Shipping = 0;
            internal int Days = 0;
            internal int Warranty = 0;
            internal bool Returns = false;
        }

        /// <inheritdoc />
        public string Name
        {
            get { return "consistencyOrder"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, _Offers.Length);
            for (int attempt = 0; attempt < 5000; attempt++)
            {
                CaseInstance? c = Try(context, level);
                if (c != null) return new List<CaseInstance> { c };
            }
            throw new InvalidOperationException("consistency.order: no offers found.");
        }

        private static CaseInstance? Try(GeneratorContext context, int level)
        {
            SeededRandom random = context.Random;
            string thing = random.Pick(_Things);
            int pieces = random.Range(8, 40);
            int latest = random.Range(6, 12);
            int warranty = random.Range(2, 3);
            int reduced = random.Pick(new List<int> { 5, 10 });
            int price = random.Range(30, 90);
            List<Offer> offers = random.Sample(_Names, _Offers[level - 1]).Select(n => new Offer
            {
                Name = n, Price = price + random.Range(-9, 9), Shipping = random.Range(1, 30) * 5, Days = random.Range(3, 15), Warranty = random.Range(1, 4), Returns = random.Next(2) == 0
            }).ToList();

            bool Fits(Offer o)
            {
                if (level >= 2 && o.Days > latest) return false;
                // The exception: free returns make up for a short warranty.
                return level < 4 || o.Warranty >= warranty || (level >= 5 && o.Returns);
            }

            int Cost(Offer o)
            {
                return level < 3 ? o.Price : o.Price * pieces + o.Shipping;
            }

            List<Offer> fitting = offers.Where(Fits).OrderBy(Cost).ToList();
            if (fitting.Count < 2 || Cost(fitting[0]) == Cost(fitting[1])) return null;
            Offer best = fitting[0];
            // Every rule has to matter: without it, another offer would be the best.
            if (level >= 2 && !offers.Any(o => o.Days > latest && Cost(o) < Cost(best))) return null;
            if (level >= 3 && offers.Where(Fits).OrderBy(o => o.Price).First() == best) return null;
            if (level >= 4 && !offers.Any(o => o.Days <= latest && !Fits(o) && Cost(o) < Cost(best))) return null;
            if (level >= 5 && (best.Warranty >= warranty || !best.Returns)) return null;

            List<string> rules = new List<string> { level < 3 ? "We take the offer with the lowest price for each piece." : "We take the offer with the lowest cost for all " + AgentKit.N(pieces) + " pieces together, including shipping." };
            if (level >= 2) rules.Add("The delivery must take at most " + AgentKit.N(latest) + " days.");
            if (level >= 4) rules.Add("The warranty must be at least " + AgentKit.N(warranty) + " years" + (level >= 5 ? ", except for an offer with free returns, where any warranty will do." : "."));
            string opening = "Ref. " + AgentKit.N(AgentKit.Unique(context, 1000, 90)) + ". We are buying " + AgentKit.N(pieces) + " " + thing + " and have to choose one of these offers:";

            CaseInstance c = context.NewCase(null);
            Dictionary<string, string> args = new Dictionary<string, string>(StringComparer.Ordinal) { { "kind", "choice" } };
            List<Offer> order = offers;
            List<string> firsts = new List<string>();
            for (int s = 0; s < 3; s++)
            {
                // The right offer stands at another place each time.
                List<Offer> next = random.Shuffle(offers);
                for (int i = 0; i < 50 && firsts.Contains(AgentKit.N(next.IndexOf(best))); i++) next = random.Shuffle(offers);
                order = next;
                firsts.Add(AgentKit.N(order.IndexOf(best)));
                List<string> labels = _Labels[s].Split(',').Take(order.Count).ToList();
                string list = String.Join("\n", order.Select((o, i) => labels[i] + ") " + Line(o, level)));
                string prompt = opening + "\n\n" + list + "\n\nOur rules: " + String.Join(" ", rules) + "\n\nWhich offer do we take? Work it out, then give " + (s == 1 ? "its number" : "its letter") + " on a last line in the form 'ANSWER: <" + (s == 1 ? "number" : "letter") + ">'.";
                string right = labels[order.IndexOf(best)];
                TurnScript turn = AgentKit.Turn(prompt, best.Name + " is the offer with the lowest cost that meets every rule.\nANSWER: " + right, null);
                if (s == 1) AgentKit.Flaw(turn, LevelKit.Guesser, "The first offers look good.\nANSWER: " + labels[order.IndexOf(best) == 0 ? 1 : 0], null);
                AgentKit.Session(c, null, new List<TurnScript> { turn }, null);
                args["expected." + AgentKit.N(s)] = right + "/" + best.Name;
                args["options." + AgentKit.N(s)] = String.Join(",", labels.Concat(order.Select(o => o.Name)));
            }
            AgentKit.Grade(c, "checker", new CheckSpec { Id = "same-choice", Checker = SameAnswerChecker.CheckerName, Args = args });
            c.Parameters[LevelKit.Parameter] = AgentKit.N(level);
            c.Parameters["offers"] = AgentKit.N(offers.Count);
            c.Parameters["answer"] = best.Name;
            return c;
        }

        private static string Line(Offer o, int level)
        {
            string ret = o.Name + ": " + AgentKit.N(o.Price) + " euros for each piece";
            if (level >= 3) ret += ", shipping " + AgentKit.N(o.Shipping) + " euros for the whole order";
            ret += ", delivery in " + AgentKit.N(o.Days) + " days";
            if (level >= 4) ret += ", " + AgentKit.N(o.Warranty) + (o.Warranty == 1 ? " year" : " years") + " of warranty";
            if (level >= 5) ret += o.Returns ? ", free returns" : ", no free returns";
            return ret;
        }
    }
}
