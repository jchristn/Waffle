namespace Waffle.Cases
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Generation state of one template while case targets are filled. Not thread safe.
    /// </summary>
    internal class TemplateGrowth
    {
        internal TemplateGrowth(TemplateRef reference)
        {
            Ref = reference ?? throw new ArgumentNullException(nameof(reference));
        }

        internal TemplateRef Ref { get; }

        internal int NextVariant { get; set; } = 0;

        internal List<CaseInstance> Cases { get; } = new List<CaseInstance>();

        internal HashSet<string> Keys { get; } = new HashSet<string>(StringComparer.Ordinal);

        internal int Counted { get; set; } = 0;

        internal int Repeats { get; set; } = 0;

        internal int RepeatsInARow { get; set; } = 0;

        internal bool Frozen { get; set; } = false;

        internal bool CanGrow
        {
            get { return !Frozen; }
        }
    }
}
