namespace Waffle.Cases
{
    using System;

    /// <summary>
    /// How many distinct, applicable cases a run generates. Variants are added per template, spread evenly over the
    /// sub-dimensions and templates of each dimension, until every dimension has at least MinPerDimension cases and
    /// every sub-dimension at least MinPerSubDimension, or its templates run out of distinct cases. A value that was
    /// assigned, even to its default, counts as given explicitly and replaces the one in a run profile.
    /// </summary>
    public class CaseTargets
    {
        private int? _MinPerDimension = null;
        private int? _MinPerSubDimension = null;
        private int? _MaxVariantsPerTemplate = null;
        private int _MaxRepeatsInARow = 12;

        /// <summary>
        /// Minimum distinct applicable cases per dimension, 1 to 5000. Default 60.
        /// Minimum 1, maximum 5000.
        /// </summary>
        public int MinPerDimension
        {
            get { return _MinPerDimension ?? 60; }
            set { _MinPerDimension = Guard.Setting(value, 1, 5000); }
        }

        /// <summary>
        /// Minimum distinct applicable cases per sub-dimension, 0 to 1000. Default 0 (only the even share of the
        /// dimension target).
        /// Minimum 0, maximum 1000.
        /// </summary>
        public int MinPerSubDimension
        {
            get { return _MinPerSubDimension ?? 0; }
            set { _MinPerSubDimension = Guard.Setting(value, 0, 1000); }
        }

        /// <summary>
        /// Most variants generated for one template before it counts as out of distinct cases. Default 500.
        /// Minimum 1, maximum 10000.
        /// </summary>
        public int MaxVariantsPerTemplate
        {
            get { return _MaxVariantsPerTemplate ?? 500; }
            set { _MaxVariantsPerTemplate = Guard.Setting(value, 1, 10000); }
        }

        /// <summary>
        /// Consecutive variants that add no new case before a template counts as out of distinct cases. Default 12.
        /// Minimum 1, maximum 1000.
        /// </summary>
        public int MaxRepeatsInARow
        {
            get { return _MaxRepeatsInARow; }
            set { _MaxRepeatsInARow = Guard.Setting(value, 1, 1000); }
        }

        internal int? GivenMinPerDimension
        {
            get { return _MinPerDimension; }
        }

        internal int? GivenMinPerSubDimension
        {
            get { return _MinPerSubDimension; }
        }

        internal int? GivenMaxVariantsPerTemplate
        {
            get { return _MaxVariantsPerTemplate; }
        }

        /// <summary>
        /// Copy.
        /// </summary>
        /// <returns>A new instance with the same values.</returns>
        public CaseTargets Clone()
        {
            return (CaseTargets)MemberwiseClone();
        }

        /// <summary>
        /// Targets for a depth name: quick 40 per dimension, standard 60, thorough 120 per dimension and 30 per
        /// sub-dimension.
        /// </summary>
        /// <param name="depth">quick, standard or thorough.</param>
        /// <returns>Targets.</returns>
        /// <exception cref="ArgumentException">Unknown depth.</exception>
        public static CaseTargets ForDepth(string depth)
        {
            switch ((depth ?? "").ToLowerInvariant())
            {
                case "quick": return new CaseTargets { MinPerDimension = 40, MinPerSubDimension = 0 };
                case "standard": return new CaseTargets { MinPerDimension = 60, MinPerSubDimension = 0 };
                case "thorough": return new CaseTargets { MinPerDimension = 120, MinPerSubDimension = 30 };
                default: throw new ArgumentException("Depth must be quick, standard or thorough, got '" + depth + "'.", nameof(depth));
            }
        }

        /// <summary>
        /// Trials per case for a depth name: quick 1, standard 3, thorough 5.
        /// </summary>
        /// <param name="depth">quick, standard or thorough.</param>
        /// <returns>Trials.</returns>
        /// <exception cref="ArgumentException">Unknown depth.</exception>
        public static int TrialsForDepth(string depth)
        {
            switch ((depth ?? "").ToLowerInvariant())
            {
                case "quick": return 1;
                case "standard": return 3;
                case "thorough": return 5;
                default: throw new ArgumentException("Depth must be quick, standard or thorough, got '" + depth + "'.", nameof(depth));
            }
        }

        /// <summary>
        /// The depth name for targets and trials, or null when they match no depth.
        /// </summary>
        /// <param name="minPerDimension">Minimum per dimension. Any value is valid.</param>
        /// <param name="minPerSubDimension">Minimum per sub-dimension. Any value is valid.</param>
        /// <param name="trials">Trials per case. Any value is valid.</param>
        /// <returns>quick, standard, thorough or null.</returns>
        public static string? DepthName(int minPerDimension, int minPerSubDimension, int trials)
        {
            foreach (string d in new[] { "quick", "standard", "thorough" })
            {
                CaseTargets t = ForDepth(d);
                if (t.MinPerDimension == minPerDimension && t.MinPerSubDimension == minPerSubDimension && TrialsForDepth(d) == trials) return d;
            }
            return null;
        }
    }
}
