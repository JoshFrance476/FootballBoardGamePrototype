using FootballGame.Core;

namespace FootballGame.Tests;

/// <summary>The Actions editor's edits (settings.py's new, duplicate, rename, delete and offsets).</summary>
public class ActionEditingTests
{
    private static Settings Load() => SettingsFile.Load(ReferenceData.SettingsPath);

    [Fact]
    public void RenamingAnActionRenamesItEverywhere()
    {
        var settings = Load();
        string old = settings.BaseActions[0];
        var player = settings.InitialSetup[Team.Home].First(each => each.Role != PlayerSetup.Goalkeeper);
        SettingsEditing.SetSlots(settings, player, [old]);
        int place = settings.Actions.IndexOf(old);

        Assert.Null(SettingsEditing.RenameAction(settings, old, "  renamed "));
        Assert.Equal("renamed", settings.Actions.GetAt(place).Key);
        Assert.Equal("renamed", settings.BaseActions[0]);
        Assert.Equal("There's already an action called 'renamed'",
                     SettingsEditing.RenameAction(settings, settings.Actions.GetAt(place == 0 ? 1 : 0).Key, "renamed"));
        Assert.Equal("A name can't be empty", SettingsEditing.RenameAction(settings, "renamed", " "));
    }

    [Fact]
    public void ADuplicateGoesRightAfterAndSharesNothing()
    {
        var settings = Load();
        string name = settings.Actions.GetAt(0).Key;
        string copy = SettingsEditing.DuplicateAction(settings, name);
        Assert.Equal($"{name} copy", copy);
        Assert.Equal(copy, settings.Actions.GetAt(1).Key);
        Assert.Equal($"{name} copy 2", SettingsEditing.DuplicateAction(settings, name));
        settings.Actions[copy].Requires = ["goalkeeper"];
        Assert.NotEqual(settings.Actions[name].Requires, settings.Actions[copy].Requires);
    }

    [Fact]
    public void DeletingAnActionTakesItOutOfEveryList()
    {
        var settings = Load();
        string name = settings.BaseActions[0];
        SettingsEditing.DeleteAction(settings, name);
        Assert.False(settings.Actions.ContainsKey(name));
        Assert.DoesNotContain(name, settings.BaseActions);
        Assert.DoesNotContain(name, settings.KeeperBaseActions);
    }

    [Fact]
    public void NewActionNamesCountUp()
    {
        var settings = Load();
        Assert.Equal("new action", SettingsEditing.NewAction(settings));
        Assert.Equal("new action 2", SettingsEditing.UnusedActionName(settings));
        Assert.Equal("There's already an action called 'new action'", SettingsEditing.ActionNameError(settings, " new action"));
    }

    [Fact]
    public void OffsetsAreStoredLikeSettingsJson()
    {
        var settings = Load();
        var action = new ActionDefinition();
        SettingsEditing.SetOffsets(settings, action, "self", [new(1, 0)]);
        Assert.False(action.Self!.IsChoice);
        SettingsEditing.SetOffsets(settings, action, "self", [new(1, 0), new(2, 0)]);
        Assert.True(action.Self!.IsChoice);
        Assert.Equal([new(1, 0), new(2, 0)], SettingsEditing.OffsetsOf(action.Self));
        SettingsEditing.SetOffsets(settings, action, "self", []);
        Assert.Null(action.Self);
        SettingsEditing.SetOffsets(settings, action, "ball", []);
        Assert.True(action.Ball!.IsChoice);
        Assert.Empty(SettingsEditing.OffsetsOf(Offsets.CarriedBall));
    }
}
