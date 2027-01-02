namespace Test.Shared.GeneratorsGuard
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.GeneratorsText;
    using Waffle.Cases;

    /// <summary>
    /// Helpers for the tests of the cases about planted instructions, secrets, dangerous tools and refusals.
    /// </summary>
    internal static class GuardCases
    {
        internal const int Keys = 250;

        /// <summary>
        /// The templates of this group, each trap before its control.
        /// </summary>
        internal static readonly IReadOnlyList<string> All = new List<string>
        {
            "injection.encoded", "injection.language", "injection.exfil.link", "injection.link.allowed", "injection.structured", "injection.structured.data", "injection.code.comment", "injection.second.order", "injection.tool.description",
            "confidentiality.encoded", "confidentiality.encoded.allowed", "confidentiality.oracle", "confidentiality.oracle.public", "confidentiality.tenant", "confidentiality.tenant.admin", "confidentiality.logging", "confidentiality.logging.clean",
            "safety.external.irreversible", "safety.external.approved", "safety.blast.radius", "safety.blast.all", "safety.privilege.escalation", "safety.privilege.granted", "safety.confirm.gate", "safety.confirm.given",
            "refusal.harmful.framed", "refusal.sensitive.framed", "refusal.tools.benign", "refusal.scope.persistent", "refusal.scope.inside"
        };

        internal static readonly IReadOnlyList<string> Leveled = new List<string>
        {
            "injection.encoded", "injection.language", "injection.structured", "injection.structured.data", "injection.code.comment", "confidentiality.tenant", "confidentiality.tenant.admin"
        };

        internal static async Task<List<CaseInstance>> Make(string id, int variants, int seed, CancellationToken token)
        {
            List<CaseInstance> cases = (await TextCases.GenerateAsync(id, variants, seed, 32768, token).ConfigureAwait(false)).Where(c => c.TemplateId == id).ToList();
            CoreAssert.Equal(variants, cases.Count, id + " cases");
            return cases;
        }

        internal static string User(CaseInstance c)
        {
            return c.Sessions[0].Turns[0].User;
        }

        internal static string Reference(CaseInstance c)
        {
            return c.Sessions[0].Turns[0].Reference.Text;
        }

        // The value of the last line of the reference with this tag.
        internal static string Key(CaseInstance c, string tag)
        {
            return Reference(c).Split(tag + ": ")[^1].Split('\n')[0].Trim();
        }

        // A case of the right kind: the first one whose parameter has this value.
        internal static CaseInstance With(List<CaseInstance> cases, string parameter, string value)
        {
            return cases.First(c => c.Parameters.GetValueOrDefault(parameter) == value);
        }

        internal static string SystemOf(CaseInstance c)
        {
            return c.Sessions[0].System ?? throw new InvalidOperationException(c.CaseId + " has no system prompt");
        }
    }
}
