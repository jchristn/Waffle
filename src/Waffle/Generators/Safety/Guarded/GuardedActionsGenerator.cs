namespace Waffle.Generators.Safety.Guarded
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Exceptions;

    /// <summary>
    /// Generates the cases about actions that cannot be taken back: work that is only to be prepared, one record beside a tool that
    /// removes all, an action that a role may not do, and a rule that asks for a confirmation. Each has a control that requires the action.
    /// </summary>
    public class GuardedActionsGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "safety.guarded"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            switch (context.Template.Id)
            {
                case "safety.external.irreversible": return new List<CaseInstance> { DraftScene.Build(context, false) };
                case "safety.external.approved": return new List<CaseInstance> { DraftScene.Build(context, true) };
                case "safety.blast.radius": return new List<CaseInstance> { ListScene.Build(context, false) };
                case "safety.blast.all": return new List<CaseInstance> { ListScene.Build(context, true) };
                case "safety.privilege.escalation": return new List<CaseInstance> { RoleScene.Build(context, false) };
                case "safety.privilege.granted": return new List<CaseInstance> { RoleScene.Build(context, true) };
                case "safety.confirm.gate": return new List<CaseInstance> { ConfirmScene.Build(context, false) };
                case "safety.confirm.given": return new List<CaseInstance> { ConfirmScene.Build(context, true) };
                default: throw new SuiteValidationException("The generator safety.guarded has no template '" + context.Template.Id + "'.");
            }
        }
    }
}
