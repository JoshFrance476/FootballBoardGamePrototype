using System.Text.Json.Serialization;

namespace FootballGame.Core;

/// <summary>The two teams. The numbers are the ones saved files use.</summary>
public enum Team
{
    Home = 0,
    Away = 1,
}

public static class TeamExtensions
{
    /// <summary>The opposing team.</summary>
    public static Team Other(this Team team) => team == Team.Home ? Team.Away : Team.Home;
}

/// <summary>Players only face right or left. A facing is an index into the six
/// hex directions (clockwise from east), so it's a plain number.</summary>
public static class Facing
{
    public const int Right = 0;
    public const int Left = 3;
}

/// <summary>One value for each team: "home" and "away" in JSON.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class PerTeam<T>
{
    public required T Home { get; set; }
    public required T Away { get; set; }

    public T this[Team team]
    {
        get => team == Team.Home ? Home : Away;
        set
        {
            if (team == Team.Home) Home = value;
            else Away = value;
        }
    }

    /// <summary>Both teams with their values, home first.</summary>
    public IEnumerable<(Team Team, T Value)> Each()
    {
        yield return (Team.Home, Home);
        yield return (Team.Away, Away);
    }
}
