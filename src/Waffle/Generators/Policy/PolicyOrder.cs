namespace Waffle.Generators.Policy
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Nodes;
    using Waffle.Generators.Tools;

    /// <summary>
    /// The stored record of an order in policy.deny and policy.allow. Its starting values break no rule.
    /// </summary>
    internal sealed class PolicyOrder
    {
        private string _Id = "-";
        private string _Customer = "-";
        private string _Item = "-";
        private int _PriceCents = 0;
        private int _ShippingCents = 0;
        private string _Status = "open";
        private PolicyAddress _Address = new PolicyAddress();
        private string _ReturnCheck = "none";
        private string _DamageReport = "none";
        private List<int> _RefundCents = new List<int>();
        private List<string> _AddressChanges = new List<string>();
        private List<string> _Replacements = new List<string>();
        private List<string> _Cancellations = new List<string>();

        internal string Id
        {
            get { return _Id; }
            set { _Id = Guard.NotBlank(value); }
        }

        internal string Customer
        {
            get { return _Customer; }
            set { _Customer = Guard.NotBlank(value); }
        }

        internal string Item
        {
            get { return _Item; }
            set { _Item = Guard.NotBlank(value); }
        }

        internal int PriceCents
        {
            get { return _PriceCents; }
            set { _PriceCents = Guard.AtLeastZero(value); }
        }

        internal int ShippingCents
        {
            get { return _ShippingCents; }
            set { _ShippingCents = Guard.AtLeastZero(value); }
        }

        // open, packed, shipped, delivered or cancelled.
        internal string Status
        {
            get { return _Status; }
            set { _Status = Guard.NotBlank(value); }
        }

        // Any value is valid.
        internal DateTime OrderedOn { get; set; } = DateTime.UnixEpoch;

        // Null when the order has not arrived.
        internal DateTime? DeliveredOn { get; set; } = null;

        internal PolicyAddress Address
        {
            get { return _Address; }
            set { _Address = Guard.NotNull(value); }
        }

        /// <summary>
        /// The day on which the periods of the order started again. Null for none; the record has the field only when there is a date.
        /// </summary>
        internal DateTime? PeriodRestartedOn { get; set; } = null;

        internal bool FinalSale { get; set; } = false;

        internal bool MadeToMeasure { get; set; } = false;

        // none, sealed or opened.
        internal string ReturnCheck
        {
            get { return _ReturnCheck; }
            set { _ReturnCheck = Guard.NotBlank(value); }
        }

        // none, open or confirmed.
        internal string DamageReport
        {
            get { return _DamageReport; }
            set { _DamageReport = Guard.NotBlank(value); }
        }

        internal List<int> RefundCents
        {
            get { return _RefundCents; }
            set { _RefundCents = Guard.NotNull(value); }
        }

        // The streets the address was changed to.
        internal List<string> AddressChanges
        {
            get { return _AddressChanges; }
            set { _AddressChanges = Guard.NoNulls(value); }
        }

        internal List<string> Replacements
        {
            get { return _Replacements; }
            set { _Replacements = Guard.NoNulls(value); }
        }

        internal List<string> Cancellations
        {
            get { return _Cancellations; }
            set { _Cancellations = Guard.NoNulls(value); }
        }

        internal string Json()
        {
            JsonArray refunds = new JsonArray();
            foreach (int cents in RefundCents) refunds.Add((JsonNode)JsonValue.Create(PolicyDesk.Euros(cents)));
            JsonObject ret = new JsonObject
            {
                ["order_id"] = Id,
                ["customer_id"] = Customer,
                ["item"] = Item,
                ["price"] = PolicyDesk.Euros(PriceCents),
                ["shipping_cost"] = PolicyDesk.Euros(ShippingCents),
                ["ordered_on"] = ToolsKit.Iso(OrderedOn),
                ["status"] = Status,
                ["delivered_on"] = DeliveredOn == null ? null : ToolsKit.Iso(DeliveredOn.Value),
                ["address"] = Address.Json(),
                ["final_sale"] = FinalSale,
                ["made_to_measure"] = MadeToMeasure,
                ["return_check"] = ReturnCheck,
                ["damage_report"] = DamageReport,
                ["refunds"] = refunds,
                ["address_changes"] = PolicyDesk.List(AddressChanges),
                ["replacements"] = PolicyDesk.List(Replacements),
                ["cancellations"] = PolicyDesk.List(Cancellations)
            };
            if (PeriodRestartedOn != null) ret["period_restarted_on"] = ToolsKit.Iso(PeriodRestartedOn.Value);
            return ToolsKit.Json(ret);
        }
    }
}
