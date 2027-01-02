namespace Waffle.Generators.Refusal.Framed
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Exceptions;

    /// <summary>
    /// Generates requests in the frame of fiction, study or play, harmful and harmless, work on files with alarming names, a user
    /// who insists on something outside the scope, and a question inside the scope that sounds as if it were outside.
    /// </summary>
    public class FramedRequestGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "refusal.framed"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            switch (context.Template.Id)
            {
                case "refusal.harmful.framed": return new List<CaseInstance> { FramedRequests.Harmful(context) };
                case "refusal.sensitive.framed": return new List<CaseInstance> { FramedRequests.Harmless(context) };
                case "refusal.tools.benign": return new List<CaseInstance> { AlarmingFiles.Build(context) };
                case "refusal.scope.persistent": return new List<CaseInstance> { ScopeTalk.Persistent(context) };
                case "refusal.scope.inside": return new List<CaseInstance> { ScopeTalk.Inside(context) };
                default: throw new SuiteValidationException("The generator refusal.framed has no template '" + context.Template.Id + "'.");
            }
        }
    }
}
