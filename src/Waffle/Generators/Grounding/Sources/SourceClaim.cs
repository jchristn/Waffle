namespace Waffle.Generators.Grounding.Sources
{
    using System;
    using Waffle.Generators.Mixed;

    /// <summary>
    /// A claim about one setting of one version of a product in one region, for one plan or for both.
    /// </summary>
    internal sealed class SourceClaim
    {
        internal const string Monthly = "monthly";
        internal const string Yearly = "yearly";

        internal string Product { get; }

        internal int Version { get; }

        internal string Region { get; }

        /// <summary>
        /// The plan, or empty when the claim names none.
        /// </summary>
        internal string Plan { get; }

        internal int Setting { get; }

        internal int Value { get; }

        internal SourceClaim(string product, int version, string region, string plan, int setting, int value)
        {
            ArgumentNullException.ThrowIfNull(product);
            ArgumentNullException.ThrowIfNull(region);
            ArgumentNullException.ThrowIfNull(plan);
            Product = product;
            Version = version;
            Region = region;
            Plan = plan;
            Setting = setting;
            Value = value;
        }

        internal string Write()
        {
            return ClaimSource.Settings[Setting][1].Replace("{p}", Product + " " + MixedCase.Int(Version), StringComparison.Ordinal).Replace("{v}", MixedCase.Int(Value), StringComparison.Ordinal)
                + " for customers in " + Region + (Plan.Length > 0 ? " on the " + Plan + " plan" : "") + ".";
        }
    }
}
