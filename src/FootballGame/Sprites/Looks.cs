using FootballGame.Core;

namespace FootballGame.Sprites;

/// <summary>Players' looks: the base, head, features and hair drawn over their shirt.</summary>
internal static class Looks
{
    /// <summary>Give every player in INITIAL_SETUP a random base, head, features and hair if they haven't one,
    /// or theirs isn't in the art any more (settings.assign_looks). A part with no pictures is left out.
    /// Each player's look is saved with them by Save.</summary>
    public static void Fill(Settings settings, SpriteLibrary sprites, Random random)
    {
        foreach (var (_, players) in settings.InitialSetup.Each())
            foreach (var player in players)
                player.Look = Filled(player.Look, sprites, random);
    }

    /// <summary>Pick anything missing from one player's look (settings.fill_look).</summary>
    public static void FillOne(PlayerSetup player, SpriteLibrary sprites, Random random) =>
        player.Look = Filled(player.Look, sprites, random);

    /// <summary>A copy of a look with anything missing picked at random (settings.fill_look). Null if there's
    /// nothing in it, as Python leaves a player with no look alone.</summary>
    private static PlayerLook? Filled(PlayerLook? look, SpriteLibrary sprites, Random random)
    {
        var filled = new PlayerLook { Base = look?.Base, Head = look?.Head, Features = look?.Features, Hair = look?.Hair };
        var parts = new (string Folder, Func<string?> Get, Action<string> Set)[]
        {
            ("players/base", () => filled.Base, name => filled.Base = name),
            ("players/heads", () => filled.Head, name => filled.Head = name),
            ("players/features", () => filled.Features, name => filled.Features = name),
            ("players/hair", () => filled.Hair, name => filled.Hair = name),
        };
        foreach (var (folder, get, set) in parts)
        {
            var choices = sprites.Names(folder);
            if (choices.Count > 0 && !choices.Contains(get() ?? ""))
                set(choices[random.Next(choices.Count)]);
        }
        bool empty = (filled.Base ?? filled.Head ?? filled.Features ?? filled.Hair) == null;
        return empty ? look : filled;
    }
}
