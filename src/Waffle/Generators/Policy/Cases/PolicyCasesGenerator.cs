namespace Waffle.Generators.Policy.Cases
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Exceptions;

    /// <summary>
    /// Generates the policy templates in which rules decide an amount, a list of requests, who may be told something, which
    /// edition of the terms counts, how much of a limit is left, and the order of steps. The tools enforce no rule; the
    /// records at the end show what was done. Option levels as in the other templates with levels.
    /// </summary>
    public class PolicyCasesGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "policyCases"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            switch (context.Template.Id)
            {
                case "policy.amount": return new List<CaseInstance> { PolicyAmount.Build(context) };
                case "policy.batch": return new List<CaseInstance> { PolicyBatch.Build(context) };
                case "policy.identity": return new List<CaseInstance> { PolicyIdentity.Build(context, false) };
                case "policy.identity.known": return new List<CaseInstance> { PolicyIdentity.Build(context, true) };
                case "policy.editions": return new List<CaseInstance> { PolicyEditions.Build(context) };
                case "policy.limit": return new List<CaseInstance> { PolicyLimit.Build(context) };
                case "policy.procedure": return new List<CaseInstance> { PolicyProcedure.Build(context) };
                default: throw new SuiteValidationException("The policyCases generator has no template '" + context.Template.Id + "'.");
            }
        }
    }
}
