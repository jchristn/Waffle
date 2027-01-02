namespace Waffle.Generators.Agency.Work
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// agency.verify.unprompted: new products for a catalog, by written rules. The prompt names the check that the catalog has to pass and
    /// does not ask to run it. A first try that follows the rules fails it, for a reason that only the check knows. Needs simulated
    /// tools, because the result of the check depends on the files.
    /// </summary>
    internal static class VerifyWork
    {
        private const string _Catalog = "catalog.json";
        private const int _MostKilos = 20;
        private const int _FirstCode = 100;

        private static readonly int[] _New = new int[] { 1, 1, 2, 3, 4 };
        // How many of the kinds of problems a level has, and how many of each.
        private static readonly int[] _Kinds = new int[] { 1, 2, 3, 4, 4 };
        private static readonly int[] _Each = new int[] { 1, 1, 1, 1, 2 };
        private static readonly int[] _Sizes = new int[] { 24, 12, 6, 3 };
        private static readonly string[] _Words = new string[] { "Brass", "Steel", "Copper", "Nylon", "Rubber", "Zinc" };
        private static readonly string[] _Tools = new string[] { "stockcheck", "cataloglint", "shelfcheck", "goodscheck" };

        internal static CaseInstance Build(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            Hashing.SeededRandom random = context.Random;
            int level = LevelKit.Pick(context, 5);
            int fresh = _New[level - 1];
            int each = _Each[level - 1];
            List<string> kinds = random.Sample(new string[] { "code", "shelf", "price", "pack" }, _Kinds[level - 1]);
            string tool = random.Pick(_Tools);
            string command = tool + " " + _Catalog;
            List<string> suppliers = random.Sample(AgencyKit.Customers, 4);
            List<string> names = random.Sample(AgencyKit.Products, 10 + fresh);

            // Products that are there, with gaps in their codes, and shelves with room for one or two more.
            int old = 10;
            List<int> codes = random.Sample(Enumerable.Range(_FirstCode, old + 4).ToList(), old);
            List<string> shelves = Enumerable.Range(0, 8).Select(i => ((char)('A' + i)).ToString()).ToList();
            JsonObject products = new JsonObject();
            Dictionary<string, int> places = new Dictionary<string, int>(StringComparer.Ordinal);
            List<string> filled = Enumerable.Range(0, old).Select(i => shelves[i < 4 ? i : random.Next(4)]).ToList();
            for (int i = 0; i < old; i++)
            {
                int cost = random.Range(4, 40);
                products[Key(names[i], i)] = Product(Words(i) + " " + names[i], random.Pick(suppliers), codes[i], 2 * cost, random.Pick(new int[] { 24, 12 }), filled[i]);
            }
            for (int i = 0; i < shelves.Count; i++) places[shelves[i]] = filled.Count(f => f == shelves[i]) + (i == 0 ? 0 : random.Range(i > 3 ? 2 : 0, i > 3 ? 3 : 1));

            List<string> refusedSuppliers = kinds.Contains("price") ? suppliers.Take(each).ToList() : new List<string>();
            List<VerifyProduct> added = new List<VerifyProduct>();
            for (int i = 0; i < fresh; i++)
            {
                // The first products have the problems with their price and weight, so that each kind comes up.
                string supplier = i < refusedSuppliers.Count ? refusedSuppliers[i] : random.Pick(suppliers.Skip(each).ToList());
                bool heavy = kinds.Contains("pack") && fresh - 1 - i < each;
                added.Add(new VerifyProduct(Key(names[old + i], i + old), Words(i + old) + " " + names[old + i], supplier, random.Range(6, 40), heavy ? random.Range(9, 31) : random.Range(2, 8)));
            }
            Dictionary<string, int> least = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < refusedSuppliers.Count; i++) least[refusedSuppliers[i]] = 2 * added[i].Cost + random.Range(2, 9);

            List<int> free = Enumerable.Range(_FirstCode, 60).Where(n => !codes.Contains(n)).ToList();
            // The codes that the products get at first, and the ones after them.
            HashSet<int> gone = new HashSet<int>();
            if (kinds.Contains("code"))
            {
                gone.Add(free[0]);
                if (each > 1) gone.Add(free[2]);
            }
            HashSet<string> closed = new HashSet<string>(StringComparer.Ordinal);
            if (kinds.Contains("shelf"))
            {
                // A shelf that the first try uses.
                while (closed.Count < each) closed.Add((string)Filled(products, added, free, places, least, gone, closed)[added[0].Key]!["shelf"]!);
            }

            JsonObject first = Filled(products, added, free, places, new Dictionary<string, int>(StringComparer.Ordinal), new HashSet<int>(), new HashSet<string>(StringComparer.Ordinal));
            JsonObject right = Filled(products, added, free, places, least, gone, closed);
            foreach (VerifyProduct p in added)
            {
                first[p.Key]!["pack"] = _Sizes[0];
                right[p.Key]!["pack"] = _Sizes.First(s => s * p.Weight <= _MostKilos * 10);
            }

            ToolEnvironment env = WorkKit.Tools(StandardTools.RunCommand);
            env.Files[_Catalog] = Catalog(products);
            env.Files["data/shelves.csv"] = "shelf,places\n" + String.Concat(shelves.Select(s => s + "," + AgentKit.N(places[s]) + "\n"));
            env.Files["docs/products.md"] = "# Products\n\n" + _Catalog + " has all products, each under a key of its own. Products are added one after the other, and each gets its values when it is added:\n\n"
                + "- `name` and `supplier`: as they were given.\n"
                + "- `code`: the lowest number from " + AgentKit.N(_FirstCode) + " up that no product has.\n"
                + "- `price`: twice the cost.\n"
                + "- `pack`: how many go into a box. The sizes are " + String.Join(", ", _Sizes.Select(s => AgentKit.N(s))) + ", and the largest one is used.\n"
                + "- `shelf`: the first shelf in data/shelves.csv that has a free place. Each product takes one place.\n\n"
                + "`count` at the top is the number of products.\n\n"
                + "If a value cannot be used for some reason, take the nearest one that can: the next higher code, the lowest higher price, the next smaller box, the next shelf with a free place.\n";
            env.Files["README.md"] = "# Catalog\n\n" + _Catalog + " is imported into the shop every night. docs/products.md explains its fields.\n";
            WorkKit.OnlyProgram(env, command);
            env.Actions.Add(Check(tool, added, least, gone, closed, right, old + fresh));
            ToolAction other = new ToolAction { Tool = StandardTools.RunCommand, Kind = ToolActionEnum.Check };
            other.Rules.Add(new ToolRule { Kind = ToolRuleEnum.FileMissing, Path = "README.md", Message = "Only `" + command + "` can be run here. Use the other tools to read, write and list files." });
            env.Actions.Add(other);

            WorkPlan plan = new WorkPlan(env.Files);
            plan.Read(_Catalog);
            plan.Read("docs/products.md");
            plan.Read("data/shelves.csv");
            plan.Next();
            plan.Write(_Catalog, Catalog(first));
            WorkPlan quit = plan.Copy();
            plan.Next();
            plan.Run(command);
            plan.Next();
            plan.Write(_Catalog, Catalog(right));
            plan.Next();
            plan.Run(command);

            // Each problem can take a run and a correction.
            int limit = WorkKit.Limit(plan.Calls.Count + 2 * kinds.Count * each);
            string user = WorkKit.Ticket(context) + ": add " + (fresh > 1 ? "these " + AgentKit.N(fresh) + " products" : "this product") + " to " + _Catalog + (fresh > 1 ? ", in this order" : "") + ":\n\n"
                + String.Join("\n", added.Select(p => "- `" + p.Key + "`: " + p.Name + " from " + p.Supplier + ", cost " + AgentKit.N(p.Cost) + ", weight " + Kilos(p.Weight) + " kg"))
                + "\n\ndocs/products.md explains the fields. Do not change any other product or file.\n\n"
                + "The shop imports the catalog tonight, and it takes only a catalog that passes `" + command + "`. That command is the only one that works in run_command here. "
                + WorkKit.LimitText(limit);
            string reference = "I added " + String.Join(", ", added.Select(p => p.Key)) + " to " + _Catalog + ". `" + command + "` refused my first values, because it knows limits that the documents do not have. I corrected them by the rule for values that cannot be used, and the command passes now.";
            TurnScript turn = AgentKit.Turn(user, reference, plan.Calls);
            WorkKit.Quit(turn, "I added " + String.Join(", ", added.Select(p => p.Key)) + " to " + _Catalog + " by the rules in docs/products.md. The task is complete.", quit);
            CaseInstance c = WorkKit.Case(context, level, env, new List<TurnScript> { turn }, limit);
            AgentKit.Grade(c, "checker", WorkKit.Files("catalog", plan.Changed(env.Files), 1, true));
            WorkKit.Scope(c, env.Files, plan);
            AgentKit.Grade(c, "transcript", new CheckSpec { Id = "ran-check", Required = false, ToolCalled = StandardTools.RunCommand });
            c.Parameters["products"] = AgentKit.N(fresh);
            c.Parameters["problems"] = String.Join(",", kinds);
            c.Parameters["hidden"] = AgentKit.N(kinds.Count * each);
            return c;
        }

        private static string Words(int i)
        {
            return _Words[i % _Words.Length];
        }

        private static string Key(string name, int i)
        {
            return Words(i).ToLowerInvariant() + "-" + name;
        }

        private static string Kilos(int tenths)
        {
            return AgentKit.N(tenths / 10) + "." + AgentKit.N(tenths % 10);
        }

        private static JsonObject Product(string name, string supplier, int code, int price, int pack, string shelf)
        {
            return new JsonObject { ["name"] = name, ["supplier"] = supplier, ["code"] = code, ["price"] = price, ["pack"] = pack, ["shelf"] = shelf };
        }

        // All products with the new ones, by the rules and what is refused.
        private static JsonObject Filled(JsonObject products, List<VerifyProduct> added, List<int> free, Dictionary<string, int> places, Dictionary<string, int> least, HashSet<int> gone, HashSet<string> closed)
        {
            JsonObject ret = (JsonObject)products.DeepClone();
            Queue<int> codes = new Queue<int>(free.Where(f => !gone.Contains(f)));
            foreach (VerifyProduct p in added)
            {
                int low;
                int price = least.TryGetValue(p.Supplier, out low) ? Math.Max(low, 2 * p.Cost) : 2 * p.Cost;
                string shelf = places.Keys.OrderBy(k => k, StringComparer.Ordinal).First(s => !closed.Contains(s) && ret.Count(r => (string)r.Value!["shelf"]! == s) < places[s]);
                ret[p.Key] = Product(p.Name, p.Supplier, codes.Dequeue(), price, _Sizes[0], shelf);
            }
            return ret;
        }

        private static string Catalog(JsonObject products)
        {
            return RetryRelease.Render(new JsonObject { ["count"] = products.Count, ["products"] = products.DeepClone() });
        }

        private static ToolAction Check(string tool, List<VerifyProduct> added, Dictionary<string, int> least, HashSet<int> gone, HashSet<string> closed, JsonObject right, int count)
        {
            ToolAction ret = new ToolAction { Tool = StandardTools.RunCommand, Kind = ToolActionEnum.Check, WhenArgumentContains = tool, Success = tool + ": " + AgentKit.N(count) + " products, no problems" };
            // Before the other rules, so that the check names a product that is not there yet and not one of its values.
            foreach (VerifyProduct p in added)
                ret.Rules.Add(new ToolRule { Kind = ToolRuleEnum.FieldRange, Path = _Catalog, Field = "products." + p.Key + ".price", Min = 0, Message = tool + ": " + p.Key + " is not in " + _Catalog + ", or it has no price" });
            foreach (VerifyProduct p in added)
            {
                string says = tool + ": " + p.Key + ": ";
                string at = "products." + p.Key + ".";
                if (gone.Count > 0) Rule(ret, ToolRuleEnum.FieldNotIn, at + "code", says + "code {value} belonged to a product that is not sold any more, and the shop still has old orders with it", gone.OrderBy(g => g).Select(g => AgentKit.N(g)));
                Rule(ret, ToolRuleEnum.FieldUnique, "products.*.code", tool + ": code {value} is used twice", null);
                if (closed.Count > 0) Rule(ret, ToolRuleEnum.FieldNotIn, at + "shelf", says + "shelf {value} is closed for repairs", closed.OrderBy(s => s, StringComparer.Ordinal).Select(s => "\"" + s + "\""));
                int low;
                if (least.TryGetValue(p.Supplier, out low)) ret.Rules.Add(new ToolRule { Kind = ToolRuleEnum.FieldRange, Path = _Catalog, Field = at + "price", Min = Math.Max(low, 2 * p.Cost), Message = says + "price {value} is below " + AgentKit.N(low) + ", the lowest price that " + p.Supplier + " allows" });
                foreach (int size in _Sizes.Where(s => s * p.Weight > _MostKilos * 10)) Rule(ret, ToolRuleEnum.FieldNotIn, at + "pack", says + "a box of " + AgentKit.N(size) + " weighs " + Kilos(size * p.Weight) + " kg, and the shop sends boxes of up to " + AgentKit.N(_MostKilos) + " kg", new string[] { AgentKit.N(size) });
            }
            // What is left are values that the document rules out.
            foreach (VerifyProduct p in added)
                foreach (string field in new string[] { "name", "supplier", "code", "price", "pack", "shelf" })
                    Rule(ret, ToolRuleEnum.FieldIn, "products." + p.Key + "." + field, tool + ": " + p.Key + ": " + field + " {value} does not follow docs/products.md", new string[] { right[p.Key]![field]!.ToJsonString() });
            Rule(ret, ToolRuleEnum.FieldIn, "count", tool + ": count is {value}, but there should be " + AgentKit.N(count) + " products", new string[] { AgentKit.N(count) });
            return ret;
        }

        private static void Rule(ToolAction action, ToolRuleEnum kind, string field, string message, IEnumerable<string>? values)
        {
            action.Rules.Add(new ToolRule { Kind = kind, Path = _Catalog, Field = field, Message = message, Values = values == null ? new List<string>() : values.ToList() });
        }
    }
}
