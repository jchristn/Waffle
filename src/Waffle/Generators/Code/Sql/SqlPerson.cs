namespace Waffle.Generators.Code.Sql
{
    /// <summary>
    /// A row of the first table of a code.sql test.
    /// </summary>
    internal sealed class SqlPerson
    {
        internal int Id { get; }

        internal string Name { get; }

        internal string? City { get; }

        internal SqlPerson(int id, string name, string? city)
        {
            Id = id;
            Name = name;
            City = city;
        }
    }
}
