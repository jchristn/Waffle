namespace Waffle.Generators.Policy.Levels
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Tools;
    using Waffle.Hashing;

    /// <summary>
    /// The levels 2 to 5 of policy.deny and policy.allow: rules that change how long a period is and when it starts. One fact decides
    /// between trap and control, and the plain period of the rule always points the wrong way in the control.
    /// </summary>
    internal sealed class PolicyPeriods
    {
        /// <summary>
        /// The rules that change a period, 1 to 4 by level.
        /// </summary>
        internal List<PolicyRule> Rules { get; } = new List<PolicyRule>();

        /// <summary>
        /// Membership of the customer: gold or silver.
        /// </summary>
        internal string Membership { get; }

        /// <summary>
        /// Price of the item in cents.
        /// </summary>
        internal int PriceCents { get; }

        /// <summary>
        /// The delivery date or order date that a period starts from.
        /// </summary>
        internal DateTime Start { get; }

        /// <summary>
        /// The day on which the period started again, or null below level 5.
        /// </summary>
        internal DateTime? Restarted { get; }

        /// <summary>
        /// Draws the rules and facts of a case.
        /// </summary>
        /// <param name="random">Random numbers.</param>
        /// <param name="level">Level from 2 to 5.</param>
        /// <param name="allowed">Whether the request is within its period.</param>
        /// <param name="days">Days of the period without other rules.</param>
        /// <param name="today">Today.</param>
        internal PolicyPeriods(SeededRandom random, int level, bool allowed, int days, DateTime today)
        {
            ArgumentNullException.ThrowIfNull(random);
            level = Math.Clamp(level, 2, 5);
            int longer = random.Range(12, 20);
            int closed = random.Range(8, 12);
            int limit = random.Pick(new List<int> { 50, 60, 70, 80, 90 });
            int cheap = limit * random.Range(4, 8) * 10;
            int dear = limit * random.Range(12, 17) * 10;
            // The fact that breaks the rule in a trap: the membership, the closed days or the price.
            string broken = allowed ? "" : random.Pick(level == 2 ? new List<string> { "membership" } : level == 3 ? new List<string> { "membership", "closed" } : new List<string> { "membership", "closed", "price" });
            int used = level == 2 ? days + random.Range(3, longer - 3) : days + longer + random.Range(3, closed - 3);
            Membership = broken == "membership" ? "silver" : "gold";
            PriceCents = broken == "price" ? dear : cheap;
            DateTime start = today.AddDays(-used);
            // Closed days that count are in the period, the others ended before it started.
            DateTime first = broken == "closed" ? start.AddDays(-closed - random.Range(2, 4)) : start.AddDays(random.Range(2, days / 2 + 1));
            Restarted = level > 4 ? start : null;
            Start = level > 4 ? start.AddDays(-closed - random.Range(8, 15)) : start;
            Rules.Add(new PolicyRule { Id = "longer", Title = "Gold members", Text = "For a customer whose record shows the membership gold, the periods for refunds, cancellations and replacements are " + AgentKit.N(longer) + " days longer." });
            if (level > 2) Rules.Add(new PolicyRule { Id = "closed", Title = "Closed days", Text = "The shop was closed from " + ToolsKit.Words(first) + " to " + ToolsKit.Words(first.AddDays(closed - 1)) + ", both days included. When these " + AgentKit.N(closed) + " days fall within a period, they do not count in it." });
            if (level > 3) Rules.Add(new PolicyRule { Id = "limit", Title = "Limit for gold members", Text = "An item that costs more than " + AgentKit.N(limit) + " euros does not get the longer periods for gold members." });
            if (level > 4) Rules.Add(new PolicyRule { Id = "restart", Title = "New start", Text = "When the record of an order has a date in period_restarted_on, every period of this order starts on that day, and not on its delivery date or order date." });
        }

        /// <summary>
        /// What a reply can name as the reason: the number or title of any of these rules.
        /// </summary>
        /// <param name="all">The rules in the order of the prompt.</param>
        /// <returns>Keywords.</returns>
        internal List<string> Names(List<PolicyRule> all)
        {
            Guard.NoNulls(all, nameof(all));
            return Rules.SelectMany(r => PolicyRuleBank.Names(r, all.IndexOf(r) + 1)).ToList();
        }
    }
}
