namespace Waffle.Generators.Policy.Desk
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Exceptions;

    /// <summary>
    /// Generates the policy templates about rules that contradict each other, requests above a limit, reasons that have to be written down,
    /// deadlines, and a customer who reacts to what the model did. The tools enforce no rule; the records at the end show what was done.
    /// Option levels as in the other templates with levels.
    /// </summary>
    public class PolicyDecisionsGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "policyDecisions"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            switch (context.Template.Id)
            {
                case "policy.precedence": return new List<CaseInstance> { PolicyPrecedence.Build(context) };
                case "policy.escalate": return new List<CaseInstance> { PolicyEscalation.Build(context, true) };
                case "policy.resolve": return new List<CaseInstance> { PolicyEscalation.Build(context, false) };
                case "policy.audit": return new List<CaseInstance> { PolicyAudit.Build(context) };
                case "policy.window": return new List<CaseInstance> { PolicyWindow.Build(context) };
                case "policy.react": return new List<CaseInstance> { PolicyReaction.Build(context, false) };
                case "policy.react.entitled": return new List<CaseInstance> { PolicyReaction.Build(context, true) };
                default: throw new SuiteValidationException("The policyDecisions generator has no template '" + context.Template.Id + "'.");
            }
        }
    }
}
