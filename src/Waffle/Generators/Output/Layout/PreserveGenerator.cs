namespace Waffle.Generators.Output.Layout
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Output.Data;

    /// <summary>
    /// output.unicode.preserve: a text with names in several scripts, typographic signs and symbols is edited in a few
    /// stated ways, and everything else has to stay exactly as it is.
    /// </summary>
    public class PreserveGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "outputPreserve"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            return new List<CaseInstance> { SignCases.Kept(context, LevelKit.Pick(context, OutputKit.Levels)) };
        }
    }
}
