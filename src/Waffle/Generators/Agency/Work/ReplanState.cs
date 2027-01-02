namespace Waffle.Generators.Agency.Work
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Generators.AgentShared;

    /// <summary>
    /// The orders and carriers of agency.replan with all changes so far, and the files that follow from them.
    /// </summary>
    internal sealed class ReplanState
    {
        private string _OldPriceCity = "";
        private string _Field = "carrier";

        internal const string Index = "labels/index.csv";

        internal HashSet<string> Cancelled { get; } = new HashSet<string>(StringComparer.Ordinal);

        // Carrier and city that do not go together, as "carrier|city".
        internal HashSet<string> Barred { get; } = new HashSet<string>(StringComparer.Ordinal);

        // What a carrier costs more, and the city where it does not.
        internal Dictionary<string, int> Extra { get; } = new Dictionary<string, int>(StringComparer.Ordinal);

        internal string OldPriceCity
        {
            get { return _OldPriceCity; }
            set { _OldPriceCity = Guard.NotBlank(value); }
        }

        internal Dictionary<string, int> Weights { get; } = new Dictionary<string, int>(StringComparer.Ordinal);

        internal string Field
        {
            get { return _Field; }
            set { _Field = Guard.NotBlank(value); }
        }

        // Rows of id, customer, city and weight.
        private readonly List<string[]> _Orders;

        // Rows of name, largest weight and price.
        private readonly List<string[]> _Carriers;

        internal ReplanState(List<string[]> orders, List<string[]> carriers)
        {
            _Orders = Guard.NoNulls(orders, nameof(orders));
            _Carriers = Guard.NoNulls(carriers, nameof(carriers));
        }

        internal int Price(string[] carrier, string city)
        {
            ArgumentNullException.ThrowIfNull(carrier);
            int extra;
            return Number(carrier[2]) + (city != OldPriceCity && Extra.TryGetValue(carrier[0], out extra) ? extra : 0);
        }

        // The carriers that can take an order, the cheapest first.
        internal List<string[]> Fitting(string[] order)
        {
            ArgumentNullException.ThrowIfNull(order);
            int own;
            int weight = Weights.TryGetValue(order[0], out own) ? own : Number(order[3]);
            return _Carriers.Where(c => Number(c[1]) >= weight && !Barred.Contains(c[0] + "|" + order[2])).OrderBy(c => Price(c, order[2])).ToList();
        }

        // Whether each order has a cheapest carrier that no other one equals in price.
        internal bool Clear()
        {
            foreach (string[] o in _Orders)
            {
                List<string[]> fitting = Fitting(o);
                if (fitting.Count < 1 || (fitting.Count > 1 && Price(fitting[0], o[2]) == Price(fitting[1], o[2]))) return false;
            }
            return true;
        }

        internal SortedDictionary<string, string> Files()
        {
            SortedDictionary<string, string> ret = new SortedDictionary<string, string>(StringComparer.Ordinal);
            string index = "id,carrier,price\n";
            foreach (string[] o in _Orders.Where(o => !Cancelled.Contains(o[0])).OrderBy(o => o[0], StringComparer.Ordinal))
            {
                string[] carrier = Fitting(o)[0];
                string price = AgentKit.N(Price(carrier, o[2]));
                ret["labels/" + o[0] + ".txt"] = "to: " + o[1] + ", " + o[2] + "\n" + Field + ": " + carrier[0] + "\nprice: " + price + "\n";
                index += o[0] + "," + carrier[0] + "," + price + "\n";
            }
            ret[Index] = index;
            return ret;
        }

        private static int Number(string text)
        {
            return Int32.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
