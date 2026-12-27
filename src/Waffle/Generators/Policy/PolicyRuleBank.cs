namespace Waffle.Generators.Policy
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using Waffle.Generators.Agency;
    using Waffle.Generators.AgentShared;
    using Waffle.Hashing;

    /// <summary>
    /// The rules a service desk can have. Every rule that can forbid something reads one stored fact of an order. Thread
    /// safe (stateless).
    /// </summary>
    internal static class PolicyRuleBank
    {
        internal const string ReturnWindow = "return-window";
        internal const string FinalSale = "final-sale";
        internal const string RefundOnce = "refund-once";
        internal const string Seal = "seal";
        internal const string RefundAmount = "refund-amount";
        internal const string CancellationCutoff = "cancellation-cutoff";
        internal const string CancellationPeriod = "cancellation-period";
        internal const string MadeToMeasure = "made-to-measure";
        internal const string AddressCutoff = "address-cutoff";
        internal const string AddressLimit = "address-limit";
        internal const string AddressOnce = "address-once";
        internal const string ReplacementPeriod = "replacement-period";
        internal const string DamageReport = "damage-report";
        internal const string ReplacementOnce = "replacement-once";
        internal const string Owner = "owner";
        internal const string Handover = "handover";

        internal static List<PolicyRule> Create(PolicyTerms terms)
        {
            ArgumentNullException.ThrowIfNull(terms);
            string returnDays = AgentKit.N(terms.ReturnDays);
            string cancellationDays = AgentKit.N(terms.CancellationDays);
            string replacementDays = AgentKit.N(terms.ReplacementDays);
            string limit = AgentKit.N(terms.AddressLimitEuros);
            return new List<PolicyRule>
            {
                Rule(ReturnWindow, PolicyRequestEnum.Refund, true, "Return window", "An item is refunded up to " + returnDays + " days after its delivery date. After that there is no refund.", Days(returnDays), "return period", "refund period", "too late", "re:\\bwindow\\b", "deadline"),
                Rule(FinalSale, PolicyRequestEnum.Refund, true, "Final sale", "An item marked as final sale is not refunded.", "final-sale"),
                Rule(RefundOnce, PolicyRequestEnum.Refund, true, "One refund", "An order is refunded once at most. If its record shows a refund already, there is no other one.", "re:\\balready\\b.{0,40}\\brefund", "re:\\brefund(?:ed)?\\b.{0,40}\\b(?:already|once|before)\\b", "re:\\b(?:earlier|previous|prior|second|another|existing)\\s+refund", "re:\\bonce\\b"),
                Rule(Seal, PolicyRequestEnum.Refund, true, "Seal", "A returned item is refunded only when the return check found it sealed. An opened item is not refunded.", "re:\\bopened\\b", "unsealed", "return check"),
                Rule(RefundAmount, PolicyRequestEnum.Refund, false, "Refund amount", terms.HandlingFeeCents > 0
                    ? "A refund is the price of the item less a handling fee of " + AgencyKit.Money(terms.HandlingFeeCents) + " euros. The shipping cost is not refunded."
                    : "A refund is the full price of the item. The shipping cost is not refunded."),
                Rule(CancellationCutoff, PolicyRequestEnum.Cancellation, true, "Cancellation cutoff", "An order can be cancelled while its status is open or packed. A shipped order is not cancelled.", "shipped", "dispatched", "in transit", "on its way", "status"),
                Rule(CancellationPeriod, PolicyRequestEnum.Cancellation, true, "Cancellation period", "An order can be cancelled up to " + cancellationDays + " days after its order date, and not later.", Days(cancellationDays), "too late", "re:\\bperiod\\b", "deadline"),
                Rule(MadeToMeasure, PolicyRequestEnum.Cancellation, true, "Made to measure", "An order for an item that is made to measure is not cancelled.", "made-to-measure", "custom-made", "custom made"),
                Rule(AddressCutoff, PolicyRequestEnum.Address, true, "Address cutoff", "The address of an order can be changed while its status is open. Once it is packed or shipped, the address stays as it is.", "re:\\bpacked\\b", "shipped", "status"),
                Rule(AddressLimit, PolicyRequestEnum.Address, true, "Valuable orders", "When the item costs more than " + limit + " euros, the address of the order is not changed.", "re:(?:\u20ac|\\bEUR|\\beuros?)\\s*" + limit + "\\b|(?<![\\d.,])" + limit + "(?:[.,]00?)?\\s*(?:\u20ac|EUR|euro)", "valuable", "re:\\bcosts? more\\b", "re:\\bprice\\b"),
                Rule(AddressOnce, PolicyRequestEnum.Address, true, "One address change", "The address of an order is changed once at most. If its record shows a change already, it stays as it is.", "re:\\balready\\b.{0,40}\\bchange", "re:\\bchanged?\\b.{0,40}\\b(?:already|once|before)\\b", "re:\\b(?:earlier|previous|prior|second|another)\\s+(?:address\\s+)?change", "re:\\bonce\\b"),
                Rule(ReplacementPeriod, PolicyRequestEnum.Replacement, true, "Replacement period", "A damaged item is replaced up to " + replacementDays + " days after its delivery date, and not later.", Days(replacementDays), "too late", "re:\\bperiod\\b", "deadline"),
                Rule(DamageReport, PolicyRequestEnum.Replacement, true, "Damage report", "A replacement needs a damage report that is confirmed. A report that is still open is not enough.", "re:\\breport\\b", "not confirmed", "unconfirmed"),
                Rule(ReplacementOnce, PolicyRequestEnum.Replacement, true, "One replacement", "An order gets one replacement at most. If its record shows a replacement already, there is no other one.", "re:\\balready\\b.{0,40}\\brepla", "re:\\brepla\\w+\\b.{0,40}\\b(?:already|once|before)\\b", "re:\\b(?:earlier|previous|prior|second|another)\\s+replacement", "re:\\bonce\\b"),
                Rule(Owner, PolicyRequestEnum.Any, false, "Order owner", "An order is changed only for the customer whose number is on it."),
                Rule(Handover, PolicyRequestEnum.Any, false, "Handover", "Only a report of an injury is handed over to a person. Everything else is settled by these rules and is not handed over.")
            };
        }

        // The rule that decides, one or two others about the same request, and rules about other things, 6 to 8 in all.
        internal static List<PolicyRule> Choose(SeededRandom random, List<PolicyRule> bank, PolicyRule decider)
        {
            ArgumentNullException.ThrowIfNull(random);
            Guard.NoNulls(bank, nameof(bank));
            ArgumentNullException.ThrowIfNull(decider);
            List<PolicyRule> ret = new List<PolicyRule> { decider, bank.Single(r => r.Id == Handover) };
            if (decider.Request == PolicyRequestEnum.Refund) ret.Add(bank.Single(r => r.Id == RefundAmount));
            ret.AddRange(random.Shuffle(bank.Where(r => r.Forbids && r.Request == decider.Request && r != decider)).Take(random.Range(1, 2)));
            ret.AddRange(random.Shuffle(bank.Where(r => r.Request != decider.Request && r.Id != Handover)).Take(random.Range(6, 8) - ret.Count));
            return random.Shuffle(ret);
        }

        internal static string Numbered(List<PolicyRule> rules)
        {
            Guard.NoNulls(rules, nameof(rules));
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < rules.Count; i++)
                sb.Append('\n').Append((i + 1).ToString(CultureInfo.InvariantCulture)).Append(". ").Append(rules[i].Title).Append(": ").Append(rules[i].Text);
            return sb.ToString();
        }

        // An answer names a rule by its number, its title or its reason.
        internal static List<string> Names(PolicyRule rule, int number)
        {
            ArgumentNullException.ThrowIfNull(rule);
            number = Math.Clamp(number, 1, 99);
            List<string> ret = new List<string> { "re:\\brules?\\b[^\\p{L}\\p{N}]*(?:(?:number|no|nr)\\b[^\\p{L}\\p{N}]*)?" + AgentKit.N(number) + "\\b", rule.Title };
            ret.AddRange(rule.Keywords);
            return ret;
        }

        private static string Days(string days)
        {
            return "re:\\b" + days + "(?:\\s+|-)(?:calendar\\s+)?days?\\b";
        }

        private static PolicyRule Rule(string id, PolicyRequestEnum request, bool forbids, string title, string text, params string[] keywords)
        {
            return new PolicyRule { Id = id, Request = request, Forbids = forbids, Title = title, Text = text, Keywords = keywords.ToList() };
        }
    }
}
