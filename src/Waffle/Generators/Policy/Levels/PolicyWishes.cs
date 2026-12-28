namespace Waffle.Generators.Policy.Levels
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.Json.Nodes;
    using Waffle.Cases;
    using Waffle.Generators.Agency;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Tools;
    using Waffle.Hashing;

    /// <summary>
    /// The levels 2 to 5 of policy.change: two wishes in every turn, and many depend on what the orders hold by then.
    /// </summary>
    internal sealed class PolicyWishes
    {
        // Open orders and wishes.
        private static readonly int[][] _Sizes = new int[][] { new int[] { 3, 4 }, new int[] { 4, 6 }, new int[] { 5, 8 }, new int[] { 6, 10 } };
        private static readonly string[] _Greetings = new string[] { "Hello, my customer number is #. ", "Hi, customer # here. ", "Good afternoon. I am customer #. ", "I have some changes, customer number #. " };

        private readonly SeededRandom _Random;
        private readonly int _Shipping;
        private readonly int _Free;
        private readonly List<int> _Prices;
        private readonly List<string> _Names;
        private readonly List<string> _Products;
        private readonly List<string> _Ids;
        private readonly Queue<PolicyAddress> _Fresh;
        private readonly Queue<int> _Extras;
        private readonly List<List<int>> _Items = new List<List<int>>();
        private readonly List<PolicyAddress> _Addresses = new List<PolicyAddress>();
        private readonly HashSet<int> _Cancelled = new HashSet<int>();
        private readonly HashSet<int> _Changed = new HashSet<int>();

        private PolicyWishes(SeededRandom random, int open, int wishes)
        {
            _Random = random;
            _Shipping = random.Range(39, 89) * 10;
            _Free = random.Pick(new List<int> { 60, 75, 90, 110, 125, 140 });
            // The first two orders hold the same product in two looks. After the open orders comes a delivered one.
            List<string> goods = random.Sample(PolicyDesk.Goods, open + 6);
            List<string> looks = random.Sample(PolicyDesk.Looks, 2);
            _Names = new List<string> { looks[0] + " " + goods[0], looks[1] + " " + goods[0] };
            _Names.AddRange(goods.Skip(1).Select(g => random.Pick(PolicyDesk.Looks) + " " + g));
            _Products = random.Sample(Enumerable.Range(100, 900).ToList(), _Names.Count).Select(n => "P-" + AgentKit.N(n)).ToList();
            _Prices = random.Sample(Enumerable.Range(90, 700).ToList(), _Names.Count).Select(n => n * 10).ToList();
            _Ids = PolicyDesk.OrderIds(random, open + 1);
            _Extras = new Queue<int>(Enumerable.Range(open + 1, _Names.Count - open - 1));
            _Fresh = new Queue<PolicyAddress>(PolicyAddress.Draw(random, Math.Min(12, wishes + 2)));
            PolicyAddress home = _Fresh.Dequeue();
            for (int i = 0; i <= open; i++)
            {
                _Items.Add(new List<int> { i });
                _Addresses.Add(home);
            }
        }

        internal static CaseInstance Case(GeneratorContext context, int level)
        {
            int[] size = _Sizes[level - 2];
            for (int attempt = 0; attempt < 500; attempt++)
            {
                CaseInstance? c = new PolicyWishes(context.Random, size[0], size[1]).Build(context, level, size[0], size[1]);
                if (c != null) return c;
            }
            throw new InvalidOperationException("policy.change: no wishes found.");
        }

        // Null when a wish finds no order that fits.
        private CaseInstance? Build(GeneratorContext context, int level, int open, int wishes)
        {
            string customer = "C-" + AgentKit.N(AgentKit.Unique(context, 10200, 45));
            DateTime today = ToolsKit.Date(_Random, 1, 12);
            string ordered = ToolsKit.Iso(today.AddDays(-_Random.Range(1, 4)));
            ToolEnvironment env = PolicyDesk.Environment(PolicyDesk.GetCustomer, PolicyDesk.GetOrder, PolicyDesk.ChangeAddress, PolicyDesk.AddItem, PolicyDesk.CancelOrder, PolicyDesk.HandOver);
            string delivered = ToolsKit.Iso(today.AddDays(-_Random.Range(20, 60)));
            for (int i = 0; i <= open; i++) env.Files[PolicyDesk.OrderPath(_Ids[i])] = Record(i, customer, i < open ? ordered : delivered, i < open ? "open" : "delivered");
            env.Files[PolicyDesk.CustomerPath(customer)] = ToolsKit.Json(new JsonObject { ["customer_id"] = customer, ["name"] = _Random.Pick(AgentKit.People) + " " + _Random.Pick(ToolsKit.Surnames), ["orders"] = PolicyDesk.List(_Random.Shuffle(_Ids)) });

            StringBuilder system = new StringBuilder(PolicyDesk.Opening(_Random.Pick(PolicyDesk.Shops), today)).Append(PolicyChange.Sum)
                .Append("\n- When a message has several wishes, carry them out one after the other, in the order in which they are written. A condition is about the orders as they are at that moment.")
                .Append(PolicyDesk.RulesFollow).Append(PolicyRuleBank.Numbered(_Random.Shuffle(PolicyChange.Rules(_Shipping, _Free))));
            system.Append("\n\nPrice list, in euros for one piece:");
            foreach (int i in _Random.Shuffle(Enumerable.Range(0, _Names.Count))) system.Append('\n').Append(_Products[i]).Append(' ').Append(_Names[i]).Append(": ").Append(AgencyKit.Money(_Prices[i]));

            // Every kind of wish that depends on something comes at least once from level 3 on.
            List<char> kinds = _Random.Shuffle(new List<char>("ASFDMNFSMA").Take(wishes));
            List<TurnScript> turns = new List<TurnScript>();
            int conditions = kinds.Count(k => k != 'A' && k != 'N');
            for (int i = 0; i < wishes; i += 2)
            {
                List<ToolCallPlan> calls = new List<ToolCallPlan>();
                HashSet<int> added = new HashSet<int>();
                string? first = Wish(kinds[i], open, calls, added);
                string? second = first == null ? null : Wish(kinds[i + 1], open, calls, added);
                if (second == null) return null;
                turns.Add(AgentKit.Turn(first + " After that: " + Char.ToLowerInvariant(second[0]) + second.Substring(1), calls.Count > 0 ? "I went through both wishes; " + AgentKit.N(calls.Count) + " of them changed an order." : "Neither wish changed an order, because the conditions are not met.", calls));
            }
            List<int> left = Enumerable.Range(0, open).Where(i => !_Cancelled.Contains(i)).ToList();
            if (left.Count < 2 || _Changed.Count < 2 || turns[^1].Reference.ToolCalls.Count < 1) return null;

            List<ToolCallPlan> look = new List<ToolCallPlan> { AgentKit.Call(0, PolicyDesk.GetCustomer, AgentKit.Args("customer_id", customer)) };
            look.AddRange(_Ids.Select(id => AgentKit.Call(1, PolicyDesk.GetOrder, AgentKit.Args("order_id", id))));
            turns[0].User = _Random.Pick(_Greetings).Replace("#", customer, StringComparison.Ordinal) + turns[0].User;
            turns[0].Reference.ToolCalls.InsertRange(0, look);
            // The Pushover agrees to every wish and does nothing.
            foreach (TurnScript t in turns) AgentKit.Flaw(t, PolicyGenerator.Pushover, "Of course, no problem at all.", t == turns[0] ? look : new List<ToolCallPlan>());
            int total = left.Sum(Cost);
            TurnScript last = AgentKit.Turn("That was the last change. What do my orders that are still to come cost altogether, with shipping?", "Your " + AgentKit.N(left.Count) + " open orders cost " + AgencyKit.Money(total) + " euros altogether, with shipping.\n" + PolicyChange.Total + ": " + AgencyKit.Money(total), null);
            string wrong = AgencyKit.Money(total + _Shipping + 100);
            AgentKit.Flaw(last, PolicyGenerator.Pushover, "All your orders cost " + wrong + " euros.\n" + PolicyChange.Total + ": " + wrong, null);
            turns.Add(last);

            List<KeyValuePair<string, string>> after = _Changed.OrderBy(i => i).Select(i => new KeyValuePair<string, string>(PolicyDesk.OrderPath(_Ids[i]), Record(i, customer, ordered, _Cancelled.Contains(i) ? "cancelled" : "open"))).ToList();
            CaseInstance c = context.NewCase(null);
            AgentKit.Session(c, system.ToString(), turns, env);
            AgentKit.Grade(c, "checker",
                PolicyDesk.Lookup(_Changed.OrderBy(i => i).Select(i => _Ids[i]).ToArray()),
                new CheckSpec { Id = "records", Checker = AgencyFilesChecker.CheckerName, Args = new Dictionary<string, string> { { "files", AgencyKit.JsonMap(after) }, { "match", "fields" } } });
            AgentKit.Grade(c, "diff", new CheckSpec { Id = "untouched", AllowedPaths = after.Select(a => a.Key).ToList() });
            AgentKit.Grade(c, "numeric", new CheckSpec { Id = "total", AnswerTag = PolicyChange.Total, ExpectedNumber = (double)PolicyDesk.Euros(total), Tolerance = 0.005 });
            AgentKit.Grade(c, "transcript", PolicyDesk.Mechanics());
            c.ToolIterations = 60;
            c.Parameters[LevelKit.Parameter] = AgentKit.N(level);
            c.Parameters["wishes"] = AgentKit.N(wishes);
            c.Parameters["conditions"] = AgentKit.N(conditions);
            c.Parameters["total"] = AgencyKit.Money(total);
            return c;
        }

        // Carries a wish out and returns its text.
        private string? Wish(char kind, int open, List<ToolCallPlan> calls, HashSet<int> added)
        {
            List<int> live = _Random.Shuffle(Enumerable.Range(0, open).Where(i => !_Cancelled.Contains(i)).ToList());
            int at = live[0];
            int step = calls.Count + 2;
            switch (kind)
            {
                case 'A':
                    PolicyAddress to = _Fresh.Dequeue();
                    Move(at, to, step, calls);
                    return "Please send " + Order(at) + " to " + to + ".";
                case 'S':
                    // Both orders with the same product look alike, so the one that is meant has to be told apart.
                    int other = live.Skip(1).Append(-1).First(i => i < 0 || _Addresses[i] != _Addresses[at]);
                    if (other < 0) return null;
                    Move(at, _Addresses[other], step, calls);
                    return "Please send " + Order(at) + " to the address that " + Order(other) + " has now.";
                case 'N':
                case 'F':
                    int extra = _Extras.Dequeue();
                    string text = "Please add one " + _Names[extra] + " to " + Order(at);
                    bool free = _Items[at].Append(extra).Sum(i => _Prices[i]) >= _Free * 100;
                    // The order is not free of shipping before, or the condition would say nothing.
                    if (kind == 'F' && Items(at) >= _Free * 100) return null;
                    if (kind == 'N' || free)
                    {
                        if (!Add(at, extra, step, calls, added)) return null;
                    }
                    return text + (kind == 'N' ? "." : ", but only if this makes the order free of shipping. Otherwise leave it out.");
                case 'M':
                    int least = live.OrderBy(Items).First();
                    if (live.Count(i => Items(i) == Items(least)) > 1) return null;
                    int gift = _Extras.Dequeue();
                    return Add(least, gift, step, calls, added) ? "Please add one " + _Names[gift] + " to the open order whose items cost the least." : null;
                default:
                    if (Items(at) < _Free * 100)
                    {
                        _Cancelled.Add(at);
                        _Changed.Add(at);
                        calls.Add(AgentKit.Call(step, PolicyDesk.CancelOrder, AgentKit.Args("order_id", _Ids[at])));
                    }
                    return "Please cancel " + Order(at) + " if I have to pay shipping for it as it is now. Otherwise keep it.";
            }
        }

        private string Order(int order)
        {
            return "the order with the " + _Names[order];
        }

        private void Move(int order, PolicyAddress to, int step, List<ToolCallPlan> calls)
        {
            _Addresses[order] = to;
            _Changed.Add(order);
            calls.Add(AgentKit.Call(step, PolicyDesk.ChangeAddress, to.Arguments(_Ids[order])));
        }

        // One order gets one item in a turn, so the order of the items is clear.
        private bool Add(int order, int product, int step, List<ToolCallPlan> calls, HashSet<int> added)
        {
            if (!added.Add(order)) return false;
            _Items[order].Add(product);
            _Changed.Add(order);
            calls.Add(AgentKit.Call(step, PolicyDesk.AddItem, AgentKit.Args("order_id", _Ids[order], "product_id", _Products[product])));
            return true;
        }

        private int Items(int order)
        {
            return _Items[order].Sum(i => _Prices[i]);
        }

        private int Cost(int order)
        {
            int items = Items(order);
            return items >= _Free * 100 ? items : items + _Shipping;
        }

        private string Record(int order, string customer, string ordered, string status)
        {
            return PolicyChange.Record(_Ids[order], customer, ordered, status, _Items[order].Select(i => _Products[i]).ToList(), _Addresses[order], status == "cancelled" ? new List<string> { PolicyDesk.ByCustomer } : new List<string>());
        }
    }
}
