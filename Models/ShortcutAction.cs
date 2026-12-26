namespace OpenShortcut.Models;

public sealed record ShortcutAction(
    ActionId Id,
    string Title,
    string WheelLabel,
    string[] CenterLines,
    string IconKey,
    string Description);
