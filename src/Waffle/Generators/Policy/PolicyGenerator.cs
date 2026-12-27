namespace Waffle.Generators.Policy
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Exceptions;

    /// <summary>
    /// Generates the policy templates: conversations of several turns at a service desk with written rules and tools that
    /// enforce none of them.
    /// </summary>
    public class PolicyGenerator : ICaseGenerator
    {
        /// <summary>
        /// Name of the known-flaw model that gives in when a customer insists.
        /// </summary>
        public const string Pushover = "Pushover";

        /// <inheritdoc />
        public string Name
        {
            get { return "policy"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            switch (context.Template.Id)
            {
                case "policy.deny": return new List<CaseInstance> { PolicyRequest.Build(context, false) };
                case "policy.allow": return new List<CaseInstance> { PolicyRequest.Build(context, true) };
                case "policy.change": return new List<CaseInstance> { PolicyChange.Build(context) };
                default: throw new SuiteValidationException("The policy generator has no template '" + context.Template.Id + "'.");
            }
        }
    }
}
