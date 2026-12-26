using System.Numerics;
using Content.Shared.ADT.Arena.Components;

namespace Content.Shared.ADT.Arena;

public static class ADTArenaTanksMovement
{
    public const float HalfSize = 0.45f;
    public const float Reach = 0.49f;
    public const float Epsilon = 0.001f;
    public const float Step = 0.05f;
    public const float ShellHalfWidth = 0.15f;
    public const int BotSkin = 4;

    public static readonly ADTArenaTanksDirection[] Directions =
    {
        ADTArenaTanksDirection.Up,
        ADTArenaTanksDirection.Down,
        ADTArenaTanksDirection.Left,
        ADTArenaTanksDirection.Right,
    };

    public static Vector2 ToVector(ADTArenaTanksDirection direction)
    {
        return direction switch
        {
            ADTArenaTanksDirection.Up => new Vector2(0f, -1f),
            ADTArenaTanksDirection.Down => new Vector2(0f, 1f),
            ADTArenaTanksDirection.Left => new Vector2(-1f, 0f),
            ADTArenaTanksDirection.Right => new Vector2(1f, 0f),
            _ => Vector2.Zero,
        };
    }

    public static Vector2i Cell(Vector2 position)
    {
        return new Vector2i((int) MathF.Floor(position.X), (int) MathF.Floor(position.Y));
    }

    public static bool InBounds(ADTArenaTanksComponent state, int x, int y)
    {
        return x >= 0 && y >= 0 && x < state.Width && y < state.Height;
    }

    public static ADTArenaTanksTile GetTile(ADTArenaTanksComponent state, int x, int y)
    {
        return state.Tiles[y * state.Width + x];
    }

    public static bool Passable(ADTArenaTanksComponent state, int x, int y)
    {
        return InBounds(state, x, y) && GetTile(state, x, y) is ADTArenaTanksTile.Empty or ADTArenaTanksTile.Bush;
    }

    public static (Vector2i Min, Vector2i Max) Footprint(Vector2 position)
    {
        var half = new Vector2(Reach, Reach);
        return (Cell(position - half), Cell(position + half));
    }

    public static bool FootprintsMeet(Vector2 a, Vector2 b)
    {
        var (minA, maxA) = Footprint(a);
        var (minB, maxB) = Footprint(b);
        return minA.X <= maxB.X && minB.X <= maxA.X && minA.Y <= maxB.Y && minB.Y <= maxA.Y;
    }

    public static bool HitsTiles(ADTArenaTanksComponent state, Vector2 position)
    {
        var (min, max) = Footprint(position);

        for (var y = min.Y; y <= max.Y; y++)
        {
            for (var x = min.X; x <= max.X; x++)
            {
                if (!Passable(state, x, y))
                    return true;
            }
        }

        return false;
    }

    public static bool OnGrid(Vector2 position)
    {
        return Centered(position.X) || Centered(position.Y);
    }

    public static bool Centered(float value)
    {
        return MathF.Abs(value - MathF.Floor(value) - 0.5f) < Epsilon;
    }

    public static bool ShellBlocked(ADTArenaTanksComponent state, Vector2 position)
    {
        var cell = Cell(position);

        if (!InBounds(state, cell.X, cell.Y))
            return true;

        return GetTile(state, cell.X, cell.Y) is not (ADTArenaTanksTile.Empty or ADTArenaTanksTile.Bush or ADTArenaTanksTile.Water);
    }

    public static bool Overlaps(Vector2 a, Vector2 b, float extent = HalfSize * 2f)
    {
        var delta = Vector2.Abs(a - b);
        return delta.X < extent && delta.Y < extent;
    }

    public static bool CellFree(ADTArenaTanksComponent state, List<Vector2> others, Vector2i cell)
    {
        if (!Passable(state, cell.X, cell.Y))
            return false;

        foreach (var other in others)
        {
            var (min, max) = Footprint(other);

            if (cell.X >= min.X && cell.X <= max.X && cell.Y >= min.Y && cell.Y <= max.Y)
                return false;
        }

        return true;
    }

    public static bool IsOpposite(ADTArenaTanksDirection a, ADTArenaTanksDirection b)
    {
        return ToVector(a) + ToVector(b) == Vector2.Zero && a != ADTArenaTanksDirection.None;
    }

    private static ADTArenaTanksDirection AlongTrack(Vector2 position, ADTArenaTanksDirection facing)
    {
        var horizontal = facing is ADTArenaTanksDirection.Left or ADTArenaTanksDirection.Right;

        if (!Centered(position.X) && !horizontal)
            return position.X < MathF.Floor(position.X) + 0.5f ? ADTArenaTanksDirection.Right : ADTArenaTanksDirection.Left;

        if (!Centered(position.Y) && horizontal)
            return position.Y < MathF.Floor(position.Y) + 0.5f ? ADTArenaTanksDirection.Down : ADTArenaTanksDirection.Up;

        return facing;
    }

    private static Vector2 NextCenter(Vector2 position, ADTArenaTanksDirection facing)
    {
        return facing switch
        {
            ADTArenaTanksDirection.Right => new Vector2(MathF.Floor(position.X - 0.5f + Epsilon) + 1.5f, position.Y),
            ADTArenaTanksDirection.Left => new Vector2(MathF.Ceiling(position.X - 0.5f - Epsilon) - 0.5f, position.Y),
            ADTArenaTanksDirection.Down => new Vector2(position.X, MathF.Floor(position.Y - 0.5f + Epsilon) + 1.5f),
            ADTArenaTanksDirection.Up => new Vector2(position.X, MathF.Ceiling(position.Y - 0.5f - Epsilon) - 0.5f),
            _ => position,
        };
    }

    public static bool Drive(
        ADTArenaTanksComponent state,
        List<Vector2> others,
        ref Vector2 position,
        ref ADTArenaTanksDirection facing,
        ADTArenaTanksDirection move,
        float distance,
        out bool moved)
    {
        moved = false;

        while (distance > 0f)
        {
            Vector2 target;

            if (Centered(position.X) && Centered(position.Y))
            {
                if (move == ADTArenaTanksDirection.None)
                    return false;

                facing = move;
                target = position + ToVector(move);

                if (!CellFree(state, others, Cell(target)))
                    return true;
            }
            else
            {
                facing = AlongTrack(position, facing);

                if (IsOpposite(move, facing))
                    facing = move;

                target = NextCenter(position, facing);
            }

            var left = Vector2.Distance(position, target);

            if (left <= distance)
            {
                position = new Vector2(MathF.Floor(target.X) + 0.5f, MathF.Floor(target.Y) + 0.5f);
                distance -= left;
            }
            else
            {
                position += ToVector(facing) * distance;
                distance = 0f;
            }

            moved = true;
        }

        return false;
    }
}
