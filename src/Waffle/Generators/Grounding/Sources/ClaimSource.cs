namespace Waffle.Generators.Grounding.Sources
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Generators.Mixed;
    using Waffle.Generators.Text;

    /// <summary>
    /// A source about one product: the versions and regions it is about, and a figure for each of some settings, with another one for the
    /// monthly plan at times.
    /// </summary>
    internal sealed class ClaimSource
    {
        /// <summary>
        /// Sentence of a source, start of a claim with {p} for the product, and unit of each setting.
        /// </summary>
        internal static readonly IReadOnlyList<string[]> Settings = new List<string[]>
        {
            new string[] { "Backups are kept for {v} days.", "{p} keeps backups for {v} days", "days", "7", "90" },
            new string[] { "A single upload can have up to {v} MB.", "{p} accepts single uploads of up to {v} MB", "MB", "20", "500" },
            new string[] { "The free trial lasts {v} days.", "{p} has a free trial of {v} days", "days", "7", "60" },
            new string[] { "Support replies within {v} hours.", "Support for {p} replies within {v} hours", "hours", "2", "72" },
            new string[] { "A contract includes {v} seats.", "A contract for {p} includes {v} seats", "seats", "3", "60" },
            new string[] { "Each key may send {v} requests per minute.", "Each key of {p} may send {v} requests per minute", "requests per minute", "30", "900" },
            new string[] { "Access logs are stored for {v} months.", "{p} stores access logs for {v} months", "months", "2", "24" }
        };

        internal string Heading { get; }

        internal string Product { get; }

        internal IReadOnlyList<int> Versions { get; }

        internal IReadOnlyList<string> Regions { get; }

        /// <summary>
        /// The figure of each setting, and the figure for the monthly plan or 0.
        /// </summary>
        internal Dictionary<int, int[]> Figures { get; } = new Dictionary<int, int[]>();

        internal ClaimSource(string heading, string product, IReadOnlyList<int> versions, IReadOnlyList<string> regions)
        {
            ArgumentNullException.ThrowIfNull(heading);
            ArgumentNullException.ThrowIfNull(product);
            ArgumentNullException.ThrowIfNull(versions);
            ArgumentNullException.ThrowIfNull(regions);
            Heading = heading;
            Product = product;
            Versions = versions;
            Regions = regions;
        }

        internal bool Overlaps(ClaimSource other)
        {
            ArgumentNullException.ThrowIfNull(other);
            return Product == other.Product && Versions.Any(other.Versions.Contains) && Regions.Any(other.Regions.Contains);
        }

        /// <summary>
        /// Whether the source is about the product, version and region of a claim and gives a figure for its setting.
        /// </summary>
        internal bool Covers(SourceClaim claim)
        {
            ArgumentNullException.ThrowIfNull(claim);
            return claim.Product == Product && Versions.Contains(claim.Version) && Regions.Contains(claim.Region) && Figures.ContainsKey(claim.Setting);
        }

        internal bool Supports(SourceClaim claim)
        {
            if (!Covers(claim)) return false;
            int[] figure = Figures[claim.Setting];
            return claim.Value == (claim.Plan == SourceClaim.Monthly && figure[1] > 0 ? figure[1] : figure[0]);
        }

        internal string Write()
        {
            List<string> sentences = new List<string> { Heading + ", " + Product + (Versions.Count > 1 ? " versions " : " version ") + CaseKit.Series(Versions.Select(v => MixedCase.Int(v)).ToList()) + ", " + CaseKit.Series(Regions.ToList()) + "." };
            foreach (KeyValuePair<int, int[]> f in Figures)
            {
                sentences.Add(Settings[f.Key][0].Replace("{v}", MixedCase.Int(f.Value[0]), StringComparison.Ordinal));
                if (f.Value[1] > 0) sentences.Add("On the monthly plan, it is " + MixedCase.Int(f.Value[1]) + " " + Settings[f.Key][2] + ".");
            }
            return String.Join(" ", sentences);
        }
    }
}
