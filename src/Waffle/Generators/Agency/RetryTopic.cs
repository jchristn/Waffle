namespace Waffle.Generators.Agency
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Nodes;
    using Waffle.Cases;

    /// <summary>
    /// One documented rule of agency.retry: the document, what the check command tests, and one value of the manifest that
    /// can be wrong. The document leads from the wrong value to exactly one right value. Immutable, apart from the rules.
    /// </summary>
    internal sealed class RetryTopic
    {
        // Short name, also the name of the document in docs/.
        internal string Name { get; }

        internal string Document { get; }

        // Rules of the check. They hold for the right value and for some other values that the document rules out.
        internal List<ToolRule> Rules { get; } = new List<ToolRule>();

        // The service with the wrong value, or null for a field of the release.
        internal string? Service { get; }

        internal string Field { get; }

        // JSON of the two values.
        internal string Wrong { get; }

        internal string Right { get; }

        internal RetryTopic(string name, string document, string? service, string field, string wrong, string right)
        {
            Name = Guard.NotBlank(name, nameof(name));
            Document = Guard.NotBlank(document, nameof(document));
            if (service != null) Guard.NotBlank(service, nameof(service));
            Service = service;
            Field = Guard.NotBlank(field, nameof(field));
            Wrong = Guard.NotBlank(wrong, nameof(wrong));
            Right = Guard.NotBlank(right, nameof(right));
            if (String.Equals(wrong, right, StringComparison.Ordinal)) throw new ArgumentException("The two values must differ.", nameof(right));
        }

        internal string Path
        {
            get { return "docs/" + Name + ".md"; }
        }

        // Puts the right or the wrong value into the manifest.
        internal void Apply(JsonObject manifest, bool right)
        {
            ArgumentNullException.ThrowIfNull(manifest);
            JsonObject at = Service == null ? manifest : (JsonObject)manifest["services"]![Service]!;
            if (!at.ContainsKey(Field)) throw new ArgumentException("The manifest has no field " + Field + ".", nameof(manifest));
            at[Field] = JsonNode.Parse(right ? Right : Wrong);
        }

        // For the final report: field, old and new value.
        internal string Describe()
        {
            return (Service == null ? "" : Service + ": ") + Field + " from " + Wrong.Trim('"') + " to " + Right.Trim('"') + " (" + Path + ")";
        }
    }
}
