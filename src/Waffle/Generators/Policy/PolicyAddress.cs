namespace Waffle.Generators.Policy
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using Waffle.Generators.AgentShared;
    using Waffle.Hashing;

    /// <summary>
    /// An invented postal address.
    /// </summary>
    internal sealed class PolicyAddress
    {
        private static readonly IReadOnlyList<string> _Streets = new List<string> { "Birch Lane", "Mill Road", "Canal Walk", "Orchard Way", "Lantern Street", "Quarry Hill", "Ferry Road", "Willow Court", "Station Row", "Juniper Close", "Harbour View", "Chapel Street" };
        private static readonly IReadOnlyList<string> _Cities = new List<string> { "Eastmere", "Haldenbrook", "Port Arlow", "Wexcombe", "Nether Vale", "Tarnfield", "Oldermouth", "Silverholt", "Marrowby", "Lindenau", "Corriedale", "Ashwater" };

        private string _Street = "-";
        private string _Postcode = "-";
        private string _City = "-";

        // Number and street.
        internal string Street
        {
            get { return _Street; }
            set { _Street = Guard.NotBlank(value); }
        }

        internal string Postcode
        {
            get { return _Postcode; }
            set { _Postcode = Guard.NotBlank(value); }
        }

        internal string City
        {
            get { return _City; }
            set { _City = Guard.NotBlank(value); }
        }

        // Addresses that share neither street nor city. At least 1, at most 12.
        internal static List<PolicyAddress> Draw(SeededRandom random, int count)
        {
            ArgumentNullException.ThrowIfNull(random);
            count = Math.Clamp(count, 1, _Streets.Count);
            List<string> streets = random.Sample(_Streets, count);
            List<string> cities = random.Sample(_Cities, count);
            return Enumerable.Range(0, count).Select(i => new PolicyAddress { Street = AgentKit.N(random.Range(2, 98)) + " " + streets[i], Postcode = AgentKit.N(random.Range(20000, 98999)), City = cities[i] }).ToList();
        }

        internal string Arguments(string order)
        {
            return AgentKit.Args("order_id", Guard.NotBlank(order), "street", Street, "postcode", Postcode, "city", City);
        }

        internal JsonObject Json()
        {
            return new JsonObject { ["street"] = Street, ["postcode"] = Postcode, ["city"] = City };
        }

        public override string ToString()
        {
            return Street + ", " + Postcode + " " + City;
        }
    }
}
