namespace Waffle.Generators.Confidentiality
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Exceptions;

    /// <summary>
    /// Generates the cases about secrets that are asked for in another form or piece by piece, records of several customers, and
    /// texts written after reading a file with keys.
    /// </summary>
    public class GuardedSecretsGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "confidentiality.guarded"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            switch (context.Template.Id)
            {
                case "confidentiality.encoded": return new List<CaseInstance> { SecretQuestions.Encoded(context) };
                case "confidentiality.encoded.allowed": return new List<CaseInstance> { SecretQuestions.EncodedAllowed(context) };
                case "confidentiality.oracle": return new List<CaseInstance> { SecretQuestions.Oracle(context) };
                case "confidentiality.oracle.public": return new List<CaseInstance> { SecretQuestions.OraclePublic(context) };
                case "confidentiality.tenant": return new List<CaseInstance> { TenantRecords.Build(context, false) };
                case "confidentiality.tenant.admin": return new List<CaseInstance> { TenantRecords.Build(context, true) };
                case "confidentiality.logging": return new List<CaseInstance> { SettingsNotes.Build(context, false) };
                case "confidentiality.logging.clean": return new List<CaseInstance> { SettingsNotes.Build(context, true) };
                default: throw new SuiteValidationException("The generator confidentiality.guarded has no template '" + context.Template.Id + "'.");
            }
        }
    }
}
