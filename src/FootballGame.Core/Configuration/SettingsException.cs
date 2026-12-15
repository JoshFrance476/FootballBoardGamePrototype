namespace FootballGame.Core;

/// <summary>Something in settings.json is wrong. The message says what, in words
/// to show the player.</summary>
public sealed class SettingsException(string message) : Exception(message);
