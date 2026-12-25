namespace Waffle.Server.Core.Database
{
    using System.Collections.Generic;

    /// <summary>
    /// One step of the schema. A released migration never changes; a new version adds a new one.
    /// </summary>
    internal sealed class Migration
    {
        internal int Version { get; }

        internal string Name { get; }

        internal IReadOnlyList<string> Statements { get; }

        internal Migration(int version, string name, IReadOnlyList<string> statements)
        {
            Version = Require.Range(version, 1, 100000, nameof(version));
            Name = Require.NotBlank(name, nameof(name));
            Statements = Require.NotNull(statements, nameof(statements));
        }
    }
}
