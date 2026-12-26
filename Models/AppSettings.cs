using System;

namespace OpenShortcut.Models;

public enum MenuTheme
{
    Light,
    Dark
}

public enum MenuPosition
{
    Cursor,
    ScreenCenter
}

public sealed class AppSettings
{
    public ActionId Up { get; set; } = ActionId.TaskManager;
    public ActionId Right { get; set; } = ActionId.DefaultBrowser;
    public ActionId Down { get; set; } = ActionId.ThisPc;
    public ActionId Left { get; set; } = ActionId.Terminal;

    public bool StartWithWindows { get; set; } = true;
    public MenuTheme Theme { get; set; } = MenuTheme.Light;
    public MenuPosition Position { get; set; } = MenuPosition.Cursor;
    public double Scale { get; set; } = 1.0;
    public double Opacity { get; set; } = 0.96;
    public int DoubleShiftMs { get; set; } = 420;
    public bool ShowHints { get; set; } = true;

    public ActionId GetAction(Direction direction) => direction switch
    {
        Direction.Up => Up,
        Direction.Right => Right,
        Direction.Down => Down,
        Direction.Left => Left,
        _ => ActionId.DefaultBrowser
    };

    public void SetAction(Direction direction, ActionId action)
    {
        switch (direction)
        {
            case Direction.Up:
                Up = action;
                break;
            case Direction.Right:
                Right = action;
                break;
            case Direction.Down:
                Down = action;
                break;
            case Direction.Left:
                Left = action;
                break;
        }
    }

    public void ResetShortcuts()
    {
        Up = ActionId.TaskManager;
        Right = ActionId.DefaultBrowser;
        Down = ActionId.ThisPc;
        Left = ActionId.Terminal;
    }

    public AppSettings Clone() => (AppSettings)MemberwiseClone();

    public void Normalize()
    {
        if (!Enum.IsDefined(Up)) Up = ActionId.TaskManager;
        if (!Enum.IsDefined(Right)) Right = ActionId.DefaultBrowser;
        if (!Enum.IsDefined(Down)) Down = ActionId.ThisPc;
        if (!Enum.IsDefined(Left)) Left = ActionId.Terminal;
        if (!Enum.IsDefined(Theme)) Theme = MenuTheme.Light;
        if (!Enum.IsDefined(Position)) Position = MenuPosition.Cursor;

        Scale = Math.Round(Math.Clamp(double.IsFinite(Scale) ? Scale : 1.0, 0.5, 1.25), 2);
        Opacity = Math.Round(Math.Clamp(double.IsFinite(Opacity) ? Opacity : 0.96, 0.65, 1.0), 2);
        DoubleShiftMs = Math.Clamp(DoubleShiftMs, 250, 700);
    }
}
