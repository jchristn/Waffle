namespace Waffle.Cases
{
    using System;
    using System.Collections.Generic;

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

        internal bool Frozen { get; set; } = false;

        internal bool Fixed { get; set; } = false;

        internal bool CanGrow
        {
            get { return !Frozen; }
        }
    }
}
