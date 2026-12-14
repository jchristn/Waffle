namespace Waffle.Generators
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;

    /// <summary>
    /// Builds the cases of a generated template from the seed. Implementations must be deterministic: the same
    /// context (seed, template, variant) must give identical cases on every platform. Use only context.Random for
    /// random choices. Implementations must be stateless.
    /// </summary>
    public interface ICaseGenerator
    {
        /// <summary>
        /// Generator name, as referenced by CaseTemplate.Generator.
        /// </summary>
        string Name { get; }

        /// <summary>
        /// Build the cases for one variant. A generator may return several cases per variant (for example one per rule
        /// count or per context length). Every case must carry a reference response that passes all of its checks.
        /// </summary>
        /// <param name="context">Generator context. Not null.</param>
        /// <returns>Cases.</returns>
        /// <exception cref="ArgumentNullException">Context is null.</exception>
        /// <exception cref="Waffle.Exceptions.SuiteValidationException">The template options are invalid.</exception>
        List<CaseInstance> Generate(GeneratorContext context);
    }
}
