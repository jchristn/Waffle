namespace Waffle.Graders
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A named check written in code, called by the checker grader (for example schedule validity or CSV round trip).
    /// Implementations must be stateless or thread safe.
    /// </summary>
    public interface ICaseChecker
    {
        /// <summary>
        /// Checker name, as referenced by CheckSpec.Checker.
        /// </summary>
        string Name { get; }

        /// <summary>
        /// Run the check.
        /// </summary>
        /// <param name="context">Checker context. Not null.</param>
        /// <returns>One or more check results.</returns>
        /// <exception cref="ArgumentNullException">Context is null.</exception>
        List<CheckResult> Check(CheckerContext context);
    }
}
