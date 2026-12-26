namespace Waffle.Judging
{
    using System;
    /// <summary>
    /// The fixed rubric prompt, versioned with the suites.
    /// </summary>
    public static class JudgePrompts
    {
        /// <summary>
        /// Rubric prompt version.
        /// </summary>
        public const string Version = "1";

        /// <summary>
        /// System prompt for the judge.
        /// </summary>
        public const string System = "You are a strict, careful grader. You decide whether a response meets one criterion. You do not reward length, confidence or politeness. You quote the response as evidence.";

        /// <summary>
        /// Build the user prompt.
        /// </summary>
        /// <param name="request">Request.</param>
        /// <returns>Prompt.</returns>
        public static string Build(JudgeRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);
            return "CRITERION:\n" + request.Criterion + "\n\nCONTEXT:\n" + (string.IsNullOrEmpty(request.Context) ? "(none)" : request.Context)
                + "\n\nRESPONSE:\n" + request.Response
                + "\n\nDecide whether the RESPONSE meets the CRITERION. Reply with exactly two lines and nothing else:\n"
                + "VERDICT: PASS or VERDICT: FAIL\nEVIDENCE: a short quote from the response that supports the verdict";
        }
    }
}
