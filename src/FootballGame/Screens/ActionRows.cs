using FootballGame.Core;
using FootballGame.Drawing;
using FootballGame.Ui;
using Microsoft.Xna.Framework;

namespace FootballGame.Screens;

/// <summary>Actions drawn as rows, for the Formation and Actions screens.</summary>
internal static class ActionRows
{
    /// <summary>An action's tags, in tag order (actions.action_tags). An action that isn't there has none.</summary>
    public static List<string> Tags(Settings settings, string name) =>
        settings.Actions.TryGetValue(name, out var action) ? ActionBuilding.TagsOf(action) : [];

    /// <summary>An action as a box: its name on the left and its tags on the right (menu.draw_action_row).</summary>
    public static void Draw(Painter painter, Rectangle rect, string name, Colour fill, Colour text, bool faded = false)
    {
        var settings = painter.Settings;
        painter.Rect(fill, rect, radius: settings.ButtonRadius);
        var tags = Tags(settings, name);
        int size = rect.Height >= 24 ? 12 : 10;
        int pills = painter.PillsWidth(tags, size);
        int nameSize = rect.Height >= 22 ? 15 : 13;
        string label = painter.Fit(name, rect.Width - pills - 30, nameSize);
        painter.Text(label, (rect.Left + 10, rect.Center.Y), nameSize, text, Anchor.MidLeft);
        if (tags.Count > 0)
            painter.DrawPills(tags, new(rect.Right - 6, rect.Center.Y), size, fromRight: true, faded: faded);
    }
}
