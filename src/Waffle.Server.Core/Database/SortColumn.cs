namespace Waffle.Server.Core.Database
{
    internal sealed class SortColumn
    {
        internal string Name { get; }

        internal SortKindEnum Kind { get; }

        internal bool Nullable { get; }

        internal SortColumn(string name, SortKindEnum kind, bool nullable)
        {
            Name = Require.NotBlank(name, nameof(name));
            Kind = Require.Defined(kind, nameof(kind));
            Nullable = nullable;
        }
    }
}
