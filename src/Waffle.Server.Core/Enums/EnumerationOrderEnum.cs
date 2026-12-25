namespace Waffle.Server.Core.Enums
{
    /// <summary>
    /// Order of a list. A list supports the orders for which it has a field.
    /// </summary>
    public enum EnumerationOrderEnum
    {
#pragma warning disable CS1591 // Each name is the field and the direction.
        CreatedAscending,
        CreatedDescending,
        NameAscending,
        NameDescending,
        PositionAscending,
        PositionDescending,
        ScoreAscending,
        ScoreDescending,
        DurationAscending,
        DurationDescending,
        TokensAscending,
        TokensDescending,
        CostAscending,
        CostDescending,
        StartedAscending,
        StartedDescending
#pragma warning restore CS1591
    }
}
