namespace OpenShortcut.Models;

public enum Direction
{
    Up,
    Right,
    Down,
    Left
}

public static class DirectionInfo
{
    public static readonly Direction[] All =
    [
        Direction.Up,
        Direction.Right,
        Direction.Down,
        Direction.Left
    ];

    public static string Label(Direction direction) => direction switch
    {
        Direction.Up => "Yukarı",
        Direction.Right => "Sağ",
        Direction.Down => "Aşağı",
        Direction.Left => "Sol",
        _ => string.Empty
    };

    public static string ArrowIcon(Direction direction) => direction switch
    {
        Direction.Up => "ArrowUp",
        Direction.Right => "ArrowRight",
        Direction.Down => "ArrowDown",
        Direction.Left => "ArrowLeft",
        _ => "Circle"
    };

    public static double AxisAngle(Direction direction) => direction switch
    {
        Direction.Up => -90,
        Direction.Right => 0,
        Direction.Down => 90,
        Direction.Left => 180,
        _ => 0
    };
}
