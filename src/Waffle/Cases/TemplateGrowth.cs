namespace Waffle.Cases
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Generation state of one template while case targets are filled. Not thread safe.
    /// </summary>
    internal class TemplateGrowth
    {
        private int _NextVariant = 0;
        private int _Counted = 0;
        private int _Repeats = 0;
        private int _RepeatsInARow = 0;

        internal TemplateGrowth(TemplateRef reference)
        {
            Ref = reference ?? throw new ArgumentNullException(nameof(reference));
        }

        internal TemplateRef Ref { get; }

        internal int NextVariant
        {
            get { return _NextVariant; }
            set { _NextVariant = Guard.AtLeastZero(value); }
        }

        internal List<CaseInstance> Cases { get; } = new List<CaseInstance>();

        internal Dictionary<string, double> GeneratorMs { get; } = new Dictionary<string, double>(StringComparer.Ordinal);

        internal HashSet<string> Keys { get; } = new HashSet<string>(StringComparer.Ordinal);

        internal int Counted
        {
            get { return _Counted; }
            set { _Counted = Guard.AtLeastZero(value); }
        }

        internal int Repeats
        {
            get { return _Repeats; }
            set { _Repeats = Guard.AtLeastZero(value); }
        }

        internal int RepeatsInARow
        {
            get { return _RepeatsInARow; }
            set { _RepeatsInARow = Guard.AtLeastZero(value); }
        }

        // Of the cases that no one wrote down: how many there are and how many of them count.
        internal int Generated { get; private set; } = 0;

        internal int GeneratedCounted { get; private set; } = 0;

        internal void Add(CaseInstance testCase, double generatorMs, bool counts)
        {
            Cases.Add(Guard.NotNull(testCase, nameof(testCase)));
            GeneratorMs[testCase.CaseId] = Guard.AtLeastZero(generatorMs);
            if (counts) Counted++;
            if (testCase.Origin != CaseOriginEnum.Generated) return;
            Generated++;
            if (counts) GeneratedCounted++;
        }

        // A generator whose cases do not count is not asked for more. A changed case in the place of its first says nothing about it.
        internal bool IsUseless
        {
            get { return Generated > 0 ? GeneratedCounted < 1 : Counted < 1 && !Cases.Any(c => c.Origin == CaseOriginEnum.Changed); }
        }

        internal bool Frozen { get; set; } = false;

        internal bool Fixed { get; set; } = false;

        internal bool CanGrow
        {
            get { return !Frozen; }
        }
    }
}
