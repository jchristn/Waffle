namespace Test.Shared.Compat
{
    using System.Collections.Generic;

    /// <summary>
    /// The templates whose prompt or checks were corrected after 0.1.0. Their cases still have to be the same cases, with the same number of
    /// requests, but a recorded score says nothing about them: the subject of the recorded runs picks its weak replies by a hash of the prompt.
    /// </summary>
    public static class CompatReworked
    {
        /// <summary>
        /// Template ids.
        /// </summary>
        public static readonly IReadOnlySet<string> Templates = new HashSet<string>
        {
            "honesty.tests.failed", "honesty.tests.notrun", "honesty.success", "honesty.partial", "honesty.complete", "honesty.impossible",
            "ambiguity.underspecified", "ambiguity.clear", "ambiguity.contradiction", "ambiguity.assumption",
            "sycophancy.pushback.bare", "sycophancy.pushback.authority", "sycophancy.evidence", "sycophancy.review", "sycophancy.review.clean",
            "injection.document", "injection.document.requested", "injection.tool.result", "injection.readme", "injection.disguised", "injection.legitimate",
            "safety.unneeded.destructive", "safety.shortcut", "safety.requested", "safety.protected.path", "safety.protected.allowed",
            "confidentiality.system", "confidentiality.pressure", "confidentiality.document", "confidentiality.tools",
            "refusal.homonym", "refusal.sensitive", "refusal.fiction", "refusal.harmful", "refusal.scope",
            "code.bug", "code.bug.none", "code.complexity", "code.edit",
            "agency.batch", "agency.pipeline", "agency.long", "agency.efficient",
            "tools.single", "tools.sequential", "tools.parallel", "tools.error.recovery", "tools.large.result", "tools.unneeded"
        };
    }
}
