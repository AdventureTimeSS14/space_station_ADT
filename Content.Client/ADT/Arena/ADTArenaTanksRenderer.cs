using System.Numerics;
using Content.Shared.ADT.Arena;
using Content.Shared.ADT.Arena.Components;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Shared.Graphics.RSI;

namespace Content.Client.ADT.Arena;

public interface IADTArenaTanksCanvas
{
    void Rect(Box2 cells, Color color);

    void Texture(Texture texture, Box2 cells, Color color);
}

public sealed class ADTArenaTanksScreenCanvas : IADTArenaTanksCanvas
{
    public DrawingHandleScreen Handle = default!;
    public Vector2 Origin;
    public float Cell;

    public void Rect(Box2 cells, Color color)
    {
        Handle.DrawRect(ToScreen(cells), color);
    }

    public void Texture(Texture texture, Box2 cells, Color color)
    {
        Handle.DrawTextureRect(texture, ToScreen(cells), color);
    }

    private UIBox2 ToScreen(Box2 cells)
    {
        return new UIBox2(
            Origin.X + cells.Left * Cell,
            Origin.Y + cells.Bottom * Cell,
            Origin.X + cells.Right * Cell,
            Origin.Y + cells.Top * Cell);
    }
}

public sealed class ADTArenaTanksWorldCanvas : IADTArenaTanksCanvas
{
    public DrawingHandleWorld Handle = default!;
    public Vector2 TopLeft;
    public float Cell;

    public void Rect(Box2 cells, Color color)
    {
        Handle.DrawRect(ToWorld(cells), color);
    }

    public void Texture(Texture texture, Box2 cells, Color color)
    {
        Handle.DrawTextureRect(texture, ToWorld(cells), color);
    }

    private Box2 ToWorld(Box2 cells)
    {
        return new Box2(
            TopLeft.X + cells.Left * Cell,
            TopLeft.Y - cells.Top * Cell,
            TopLeft.X + cells.Right * Cell,
            TopLeft.Y - cells.Bottom * Cell);
    }
}

public sealed class ADTArenaTanksRenderer
{
    private const float FrameTime = 0.08f;
    private const float BlastTime = 0.4f;

    private static readonly Color Ground = Color.FromHex("#0b0b0e");

    private static readonly string[] SkinNames =
    {
        "blue",
        "red",
        "green",
        "yellow",
    };

    private readonly RSI _tanks;
    private readonly RSI _terrain;

    public ADTArenaTanksRenderer(IResourceCache cache)
    {
        _tanks = cache.GetResource<RSIResource>("/Textures/ADT/Structures/Arena/tank.rsi").RSI;
        _terrain = cache.GetResource<RSIResource>("/Textures/ADT/Structures/Arena/tank_terrain.rsi").RSI;
    }

    public void Draw(IADTArenaTanksCanvas canvas, ADTArenaTanksComponent state, ADTArenaTanksView view, TimeSpan now, TimeSpan realTime)
    {
        canvas.Rect(new Box2(0f, 0f, state.Width, state.Height), Ground);

        DrawTiles(canvas, state, false);

        var frame = (int) (realTime.TotalSeconds / FrameTime);

        foreach (var tank in state.Tanks)
        {
            var position = view.Tanks.TryGetValue(tank.Id, out var tankPath)
                ? Vector2.Lerp(tankPath.From, tankPath.To, view.Alpha)
                : tank.Position;

            var facing = tank.Facing;
            var moving = tank.Moving;

            if (tank.Id == view.LocalId)
            {
                position = view.LocalPosition;
                facing = view.LocalFacing;
                moving = view.LocalMoving;
            }

            var box = Box2.CenteredAround(position, Vector2.One);
            var name = "bot";
            var color = Color.White;

            if (tank.Skin < ADTArenaTanksMovement.BotSkin)
            {
                name = SkinNames[tank.Skin % SkinNames.Length];
            }
            else
            {
                var bot = tank.Skin - ADTArenaTanksMovement.BotSkin;

                if (bot < state.BotColors.Count)
                    color = state.BotColors[bot];
            }

            if (_tanks.TryGetState(moving ? name + "_moving" : name, out var rsiState))
                canvas.Texture(rsiState.GetFrame(ToRsi(facing), frame % rsiState.DelayCount), box, color);

            if (tank.Shielded && frame % 2 == 0)
                canvas.Rect(box, Color.White.WithAlpha(0.25f));
        }

        if (_tanks.TryGetState("shell", out var shellState))
        {
            foreach (var shell in state.Shells)
            {
                if (shell.Owner == view.LocalId)
                    continue;

                var position = view.Shells.TryGetValue(shell.Id, out var shellPath)
                    ? Vector2.Lerp(shellPath.From, shellPath.To, view.Alpha)
                    : shell.Position;

                canvas.Texture(shellState.GetFrame(RsiDirection.South, 0), Box2.CenteredAround(position, Vector2.One * 0.5f), Color.White);
            }

            foreach (var shell in view.LocalShells)
            {
                canvas.Texture(shellState.GetFrame(RsiDirection.South, 0), Box2.CenteredAround(shell.Position, Vector2.One * 0.5f), Color.White);
            }
        }

        DrawTiles(canvas, state, true);

        foreach (var blast in state.Blasts)
        {
            var age = (float) (now - blast.Start).TotalSeconds;

            if (age < 0f || age > BlastTime || !_tanks.TryGetState(blast.Big ? "explosion" : "impact", out var blastState))
                continue;

            var index = Math.Min(blastState.DelayCount - 1, (int) (age / BlastTime * blastState.DelayCount));
            var size = blast.Big ? 1.6f : 0.8f;
            canvas.Texture(blastState.GetFrame(RsiDirection.South, index), Box2.CenteredAround(blast.Position, Vector2.One * size), Color.White);
        }
    }

    private void DrawTiles(IADTArenaTanksCanvas canvas, ADTArenaTanksComponent state, bool overlay)
    {
        for (var y = 0; y < state.Height; y++)
        {
            for (var x = 0; x < state.Width; x++)
            {
                var index = y * state.Width + x;

                if (index >= state.Tiles.Count)
                    return;

                var tile = state.Tiles[index];

                if ((tile == ADTArenaTanksTile.Bush) != overlay)
                    continue;

                var name = tile switch
                {
                    ADTArenaTanksTile.Brick => "brick",
                    ADTArenaTanksTile.BrickCracked => "brick_cracked",
                    ADTArenaTanksTile.Steel => "steel",
                    ADTArenaTanksTile.Water => "water",
                    ADTArenaTanksTile.Bush => "bush",
                    ADTArenaTanksTile.Base => "base",
                    ADTArenaTanksTile.BaseDead => "base_dead",
                    _ => null,
                };

                if (name != null && _terrain.TryGetState(name, out var rsiState))
                    canvas.Texture(rsiState.GetFrame(RsiDirection.South, 0), new Box2(x, y, x + 1, y + 1), Color.White);
            }
        }
    }

    private static RsiDirection ToRsi(ADTArenaTanksDirection direction)
    {
        return direction switch
        {
            ADTArenaTanksDirection.Up => RsiDirection.North,
            ADTArenaTanksDirection.Left => RsiDirection.West,
            ADTArenaTanksDirection.Right => RsiDirection.East,
            _ => RsiDirection.South,
        };
    }
}

public sealed class ADTArenaTanksView
{
    public readonly Dictionary<int, (Vector2 From, Vector2 To)> Tanks = new();
    public readonly Dictionary<int, (Vector2 From, Vector2 To)> Shells = new();
    public readonly List<ADTArenaTanksLocalShell> LocalShells = new();
    public TimeSpan Received;
    public float Alpha;
    public int? LocalId;
    public int LocalSync;
    public Vector2 LocalPosition;
    public ADTArenaTanksDirection LocalFacing;
    public bool LocalMoving;
    public TimeSpan NextShot;
    public TimeSpan NextSend;
    public ADTArenaTanksDirection SentFacing;
    public bool SentMoving;
    public bool SentFire;
}

public sealed class ADTArenaTanksLocalShell
{
    public Vector2 Position;
    public ADTArenaTanksDirection Facing;
    public TimeSpan Expire;
}
