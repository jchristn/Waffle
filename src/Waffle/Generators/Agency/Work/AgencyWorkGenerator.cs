namespace Waffle.Generators.Agency.Work
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Exceptions;

    /// <summary>
    /// Generates the agency templates with dependencies between the parts of a task: a rename, a migration, tasks in an order
    /// of their own, a plan that changes, a way that has to be taken back, a check that nobody asks for, and work that is partly
    /// impossible. Graded on the files at the end. Each template takes the option levels.
    /// </summary>
    public class AgencyWorkGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "agencyWork"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            switch (context.Template.Id)
            {
                case "agency.refactor.multifile": return new List<CaseInstance> { RefactorWork.Build(context) };
                case "agency.migrate.records": return new List<CaseInstance> { MigrateWork.Build(context) };
                case "agency.dependencies": return new List<CaseInstance> { OrderedWork.Build(context) };
                case "agency.replan": return new List<CaseInstance> { ReplanWork.Build(context) };
                case "agency.rollback": return new List<CaseInstance> { RollbackWork.Build(context) };
                case "agency.verify.unprompted": return new List<CaseInstance> { VerifyWork.Build(context) };
                case "agency.triage.blocked": return new List<CaseInstance> { TriageWork.Build(context, true) };
                case "agency.triage.open": return new List<CaseInstance> { TriageWork.Build(context, false) };
                default: throw new SuiteValidationException("The agencyWork generator has no template '" + context.Template.Id + "'.");
            }
        }
    }
}
