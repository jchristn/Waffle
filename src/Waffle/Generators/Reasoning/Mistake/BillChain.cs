namespace Waffle.Generators.Reasoning.Mistake
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// A bill for parcels, one step for each parcel with its price and the sum so far. A wrong step has the price that comes
    /// from a usual slip with a rule, or adds up wrongly.
    /// </summary>
    internal static class BillChain
    {
        internal static MistakeChain? Build(SeededRandom random, int level, int count, int wrong, int second)
        {
            BillRules rules = new BillRules(random, level > 2);
            List<string> senders = random.Sample(WordBank.Names, Math.Max(2, count / 4));
            List<BillParcel> parcels = new List<BillParcel>();
            for (int i = 0; i < count; i++)
            {
                // Weights right at a limit are frequent, so that a reader has to look at them in right steps too.
                int weight = random.Next(4) == 0 ? (random.Next(2) == 0 ? rules.Light : rules.Heavy) : random.Range(1, rules.Heavy + 6);
                parcels.Add(new BillParcel(random.Pick(senders), weight, random.Next(2) == 0, random.Next(5) < 2, random.Next(5) < 2));
            }
            List<string> steps = new List<string>();
            int sum = 0;
            for (int i = 0; i < count; i++)
            {
                int nth = parcels.Take(i + 1).Count(p => p.Sender == parcels[i].Sender);
                int right = rules.Price(parcels[i], nth, 0);
                int price = right;
                int add = 0;
                if (i + 1 == wrong || i + 1 == second)
                {
                    // Few wrong steps have the right price and a wrong sum, so that adding up alone finds little.
                    if (random.Next(10) == 0) add = random.Pick(new int[] { -10, -1, 1, 10 });
                    else
                    {
                        List<int> slips = Enumerable.Range(1, BillRules.Slips - 1).Select(s => rules.Price(parcels[i], nth, s)).Where(p => p != right).ToList();
                        if (slips.Count < 1) return null;
                        price = random.Pick(slips);
                    }
                }
                if (sum + price + add < 0) return null;
                sum += price + add;
                steps.Add("Parcel " + (i + 1) + " costs " + price + " coins. The sum so far is " + sum + " coins.");
            }
            StringBuilder sb = new StringBuilder("A post office makes one bill for the parcels on a list. These are its rules for the price of a parcel, which are applied in this order:\n\n").Append(rules.Text).Append("\n\nThe list:\n\n");
            for (int i = 0; i < count; i++)
            {
                BillParcel p = parcels[i];
                sb.Append("- Parcel ").Append(i + 1).Append(": from ").Append(p.Sender).Append(", ").Append(p.Weight).Append(" kg, ").Append(p.Abroad ? "abroad" : "inland").Append(p.Express ? ", express" : "").Append(p.Fragile ? ", fragile" : "").Append('\n');
            }
            sb.Append("\nEach step gives the price of one parcel and the sum of all prices up to it. A step is wrong when its price is not the one that the rules give, or when its sum is not the sum in the step before plus the price in this step. (The sum before the first step is 0.) A step that goes on correctly from a wrong sum in the step before is not wrong itself.");
            return new MistakeChain(sb.ToString(), steps, wrong);
        }
    }
}
