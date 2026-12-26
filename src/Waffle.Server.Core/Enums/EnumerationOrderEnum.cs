namespace Waffle.Server.Core.Enums
{
    /// <summary>
    /// Order of a list. A list supports the orders for which it has a field.
    /// <c>activeDescending</c> gives the runs that have not ended first, and the newest first in both groups.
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
        StartedDescending,
        ActiveAscending,
        ActiveDescending
#pragma warning restore CS1591
    }
}
