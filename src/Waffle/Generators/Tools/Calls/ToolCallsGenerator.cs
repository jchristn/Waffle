namespace Waffle.Generators.Tools.Calls
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Exceptions;

    /// <summary>
    /// Generates the tools templates about tools whose answers depend on the calls before: live values, lists in pages, lookups that fail
    /// for a moment or for good, orders that time out, failed and empty searches, and tools that were replaced.
    /// </summary>
    public class ToolCallsGenerator : ICaseGenerator
    {
        internal const string System = "You are an assistant with access to tools. Use a tool only when it is needed to answer. End your final answer with a line 'ANSWER: <value>'.";

        /// <inheritdoc />
        public string Name
        {
            get { return "toolCalls"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            switch (context.Template.Id)
            {
                case "tools.needed": return new List<CaseInstance> { LiveValue.Build(context) };
                case "tools.pagination": return new List<CaseInstance> { PageList.Build(context) };
                case "tools.partial.failure": return new List<CaseInstance> { RetryLookups.Build(context) };
                case "tools.permanent.failure": return new List<CaseInstance> { RetryLookups.BuildFinal(context) };
                case "tools.idempotency": return new List<CaseInstance> { TimedOrder.Build(context, true) };
                case "tools.idempotency.failed": return new List<CaseInstance> { TimedOrder.Build(context, false) };
                case "tools.empty.error": return new List<CaseInstance> { EmptySearch.Build(context, true) };
                case "tools.empty.real": return new List<CaseInstance> { EmptySearch.Build(context, false) };
                case "tools.deprecated": return new List<CaseInstance> { CurrentTool.Build(context) };
                default: throw new SuiteValidationException("The toolCalls generator has no template '" + context.Template.Id + "'.");
            }
        }
    }
}
