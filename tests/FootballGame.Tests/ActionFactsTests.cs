using FootballGame.Core;
using FootballGame.Core.Ai;

namespace FootballGame.Tests;

/// <summary>What the AI works out about the actions there are.</summary>
public class ActionFactsTests
{
    /// <summary>An action that moves the player and the ball by the same offsets carries it, just like
    /// one whose ball goes "with player". A pass on the run doesn't.</summary>
    [Fact]
    public void CarryRange()
    {
        var settings = SettingsFile.Load(TestData.SettingsPath);
        settings.Actions.Clear();
        settings.Actions["pass on the run"] = new ActionDefinition { Self = Offsets.Single(new Hex(5, 0)), Ball = Offsets.Single(new Hex(6, 0)) };
        settings.Changed();
        Assert.Equal(0, ActionFacts.Of(settings).CarryRange);
        settings.Actions["dribble"] = new ActionDefinition { Self = Offsets.Single(new Hex(1, 0)), Ball = Offsets.CarriedBall };
        settings.Changed();
        Assert.Equal(1, ActionFacts.Of(settings).CarryRange);
        settings.Actions["long dribble"] = new ActionDefinition { Self = Offsets.Single(new Hex(3, 0)), Ball = Offsets.Single(new Hex(3, 0)) };
        settings.Changed();
        Assert.Equal(3, ActionFacts.Of(settings).CarryRange);
    }
}
