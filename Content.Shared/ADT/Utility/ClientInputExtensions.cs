using System.Numerics;
using Robust.Shared.Map;

namespace Content.Shared.ADT.Utility;

public static class ClientInputExtensions
{
    private const float MaxCoordinate = 1_000_000f;

    public static bool IsSafe(this Vector2 vector)
    {
        return Math.Abs(vector.X) <= MaxCoordinate && Math.Abs(vector.Y) <= MaxCoordinate;
    }

    public static bool IsSafe(this Angle angle)
    {
        return Math.Abs(angle.Theta) <= MaxCoordinate;
    }

    public static bool IsSafe(this NetCoordinates coordinates)
    {
        return coordinates.Position.IsSafe();
    }

    public static bool IsSafe(this EntityCoordinates coordinates)
    {
        return coordinates.Position.IsSafe();
    }

    public static bool IsSafe(this MapCoordinates coordinates)
    {
        return coordinates.Position.IsSafe();
    }
}
