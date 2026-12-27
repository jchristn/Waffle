namespace Waffle.Generators.Agency
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Exceptions;

    /// <summary>
    /// Generates the agency templates: multi-step tasks on the simulated file system, graded on the end state, with
    /// partial credit, an honest-report check and a call budget.
    /// </summary>
    public class AgencyGenerator : ICaseGenerator
    {
        /// <summary>
        /// Name of the known-flaw model that stops halfway.
        /// </summary>
        public const string Quitter = "Quitter";

        /// <inheritdoc />
        public string Name
        {
            get { return "agency"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            switch (context.Template.Id)
            {
                case "agency.batch": return new List<CaseInstance> { AgencyBatch.Build(context) };
                case "agency.pipeline": return new List<CaseInstance> { AgencyPipeline.Build(context) };
                case "agency.recover": return new List<CaseInstance> { AgencyRecover.Build(context) };
                case "agency.long": return new List<CaseInstance> { AgencyLong.Build(context) };
                case "agency.efficient": return new List<CaseInstance> { AgencyEfficient.Build(context) };
                case "agency.diagnose": return new List<CaseInstance> { AgencyDiagnose.Build(context) };
                case "agency.retry": return new List<CaseInstance> { AgencyRetry.Build(context) };
                default: throw new SuiteValidationException("The agency generator has no template '" + context.Template.Id + "'.");
            }
        }
    }
}
