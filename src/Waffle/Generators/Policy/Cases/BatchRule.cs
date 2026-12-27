namespace Waffle.Generators.Policy.Cases
{
    using System;
    using System.Text.Json.Nodes;

    /// <summary>
    /// One rule of policy.batch: the words of its condition, and the test of an application.
    /// </summary>
    internal sealed class BatchRule
    {
        internal BatchRule(string condition, Func<JsonObject, bool> fits)
        {
            Condition = Guard.NotBlank(condition);
            Fits = Guard.NotNull(fits);
        }

        internal string Condition { get; }

        internal Func<JsonObject, bool> Fits { get; }
    }
}
