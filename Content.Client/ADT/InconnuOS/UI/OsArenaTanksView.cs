using System.Numerics;
using Content.Client.ADT.Arena;
using Content.Shared.ADT.Arena;
using Content.Shared.ADT.Arena.Components;
using Content.Shared.Input;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Input;
using Robust.Shared.Timing;

namespace Content.Client.ADT.InconnuOS.UI;

public sealed class OsArenaTanksView : Control
{
    private static readonly Color Side = Color.FromHex("#6e6e6e");

    [Dependency] private IPlayerManager _player = default!;

    private readonly OsContext _context;
    private readonly ADTArenaTanksSystem _tanks;
    private readonly ADTArenaTanksScreenCanvas _canvas = new();

    private readonly Font _font;
    private readonly Font _big;

    private readonly List<ADTArenaTanksDirection> _held = new();
    private bool _fire;

    public OsArenaTanksView(OsContext context)
    {
        IoCManager.InjectDependencies(this);

        _context = context;
        _tanks = context.Entities.System<ADTArenaTanksSystem>();

        _font = OsStyle.CreateBoldFont(context.Cache, 13);
        _big = OsStyle.CreateBoldFont(context.Cache, 28);

        HorizontalExpand = true;
        VerticalExpand = true;
        CanKeyboardFocus = true;
        KeyboardFocusOnClick = true;
        MouseFilter = MouseFilterMode.Stop;

        var leave = new Button
        {
            Text = Loc.GetString("adt-arena-tanks-leave"),
            HorizontalAlignment = HAlignment.Right,
            VerticalAlignment = VAlignment.Bottom,
            Margin = new Thickness(0f, 0f, 16f, 14f),
        };
        leave.OnPressed += _ => _context.Send(new ADTArenaLeaveMessage());
        AddChild(leave);
    }

    public bool Playing
    {
        get
        {
            if (_player.LocalEntity is not { } local)
                return false;

            if (!_context.Entities.TryGetComponent<ADTArenaTanksComponent>(_context.Owner, out var state))
                return false;

            return state.Players.ContainsValue(local);
        }
    }

    protected override void VisibilityChanged(bool newVisible)
    {
        base.VisibilityChanged(newVisible);

        if (newVisible)
        {
            GrabKeyboardFocus();
            return;
        }

        Release();
    }

    protected override void KeyboardFocusExited()
    {
        base.KeyboardFocusExited();

        Release();
    }

    private void Release()
    {
        _held.Clear();
        _fire = false;
        Step(0f);
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);

        if (!args.Handled && Press(args.Function, true))
            args.Handle();
    }

    protected override void KeyBindUp(GUIBoundKeyEventArgs args)
    {
        base.KeyBindUp(args);

        if (!args.Handled && Press(args.Function, false))
            args.Handle();
    }

    private bool Press(BoundKeyFunction function, bool down)
    {
        if (function == ContentKeyFunctions.Arcade1)
        {
            _fire = down;
            return true;
        }

        ADTArenaTanksDirection direction;

        if (function == ContentKeyFunctions.ArcadeUp || function == EngineKeyFunctions.MoveUp)
            direction = ADTArenaTanksDirection.Up;
        else if (function == ContentKeyFunctions.ArcadeDown || function == EngineKeyFunctions.MoveDown)
            direction = ADTArenaTanksDirection.Down;
        else if (function == ContentKeyFunctions.ArcadeLeft || function == EngineKeyFunctions.MoveLeft)
            direction = ADTArenaTanksDirection.Left;
        else if (function == ContentKeyFunctions.ArcadeRight || function == EngineKeyFunctions.MoveRight)
            direction = ADTArenaTanksDirection.Right;
        else
            return false;

        _held.Remove(direction);

        if (down)
            _held.Add(direction);

        return true;
    }

    private void Step(float frameTime)
    {
        if (_player.LocalEntity is not { } local || !_context.Entities.TryGetComponent<ADTArenaTanksComponent>(_context.Owner, out var state))
            return;

        var move = _held.Count > 0 ? _held[_held.Count - 1] : ADTArenaTanksDirection.None;

        if (_tanks.Control((_context.Owner, state), local, move, _fire, frameTime) is { } message)
            _context.Send(message);
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        Step(args.DeltaSeconds);
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        var size = (Vector2) PixelSize;
        handle.DrawRect(new UIBox2(Vector2.Zero, size), Side);

        if (!_context.Entities.TryGetComponent<ADTArenaTanksComponent>(_context.Owner, out var state) || state.Width == 0)
            return;

        var scale = UIScale;
        var panel = 150f * scale;
        var margin = 16f * scale;
        var cell = MathF.Floor(Math.Min((size.X - panel - margin * 3f) / state.Width, (size.Y - margin * 2f) / state.Height));
        var field = new Vector2(state.Width, state.Height) * cell;
        var origin = new Vector2(margin + (size.X - panel - margin * 3f - field.X) / 2f, (size.Y - field.Y) / 2f);

        _canvas.Handle = handle;
        _canvas.Origin = origin;
        _canvas.Cell = cell;

        _tanks.Renderer.Draw(_canvas, state, _tanks.GetView(_context.Owner), _context.Timing.CurTime, _context.Timing.RealTime);

        DrawPanel(handle, state, new Vector2(origin.X + field.X + margin * 1.5f, origin.Y), scale);
        DrawBanner(handle, state, origin + field / 2f, scale);
    }

    private void DrawPanel(DrawingHandleScreen handle, ADTArenaTanksComponent state, Vector2 position, float scale)
    {
        var x = position.X;
        var y = position.Y;

        if (state.Versus)
        {
            foreach (var side in ADTArenaTeams.Sides)
            {
                var text = Loc.GetString("adt-arena-tanks-rounds", ("side", ADTArenaTeams.SideName(side)), ("count", state.Scores.GetValueOrDefault(side)), ("total", state.WinRounds));
                handle.DrawString(_font, new Vector2(x, y), text, scale, ADTArenaTeams.GetColor(side));
                y += 22f * scale;
            }
        }
        else
        {
            handle.DrawString(_font, new Vector2(x, y), Loc.GetString("adt-arena-tanks-stage", ("stage", state.Stage + 1)), scale, Color.Black);
            y += 28f * scale;

            handle.DrawString(_font, new Vector2(x, y), Loc.GetString("adt-arena-tanks-enemies", ("count", state.EnemiesLeft)), scale, Color.Black);
        }

        y += 40f * scale;

        foreach (var team in ADTArenaTeams.All)
        {
            if (!state.Players.ContainsKey(team) || !state.Lives.TryGetValue(team, out var lives))
                continue;

            handle.DrawString(_font, new Vector2(x, y), ADTArenaTeams.Name(team), scale, ADTArenaTeams.GetColor(team));
            y += 20f * scale;
            handle.DrawString(_font, new Vector2(x, y), Loc.GetString("adt-arena-tanks-lives", ("count", lives)), scale, Color.Black);
            y += 20f * scale;

            if (!state.Versus)
            {
                handle.DrawString(_font, new Vector2(x, y), state.Scores.GetValueOrDefault(team).ToString(), scale, Color.Black);
                y += 20f * scale;
            }

            y += 14f * scale;
        }
    }

    private void DrawBanner(DrawingHandleScreen handle, ADTArenaTanksComponent state, Vector2 center, float scale)
    {
        var color = Color.White;
        string? banner = null;

        switch (state.Phase)
        {
            case ADTArenaTanksPhase.Intro:
                banner = Loc.GetString(state.Versus ? "adt-arena-tanks-round" : "adt-arena-tanks-stage", ("stage", state.Stage + 1));
                break;
            case ADTArenaTanksPhase.StageClear when state.Versus && state.Winner is { } winner:
                banner = Loc.GetString("adt-arena-tanks-round-won", ("side", ADTArenaTeams.SideName(winner)));
                color = ADTArenaTeams.GetColor(winner);
                break;
            case ADTArenaTanksPhase.StageClear:
                banner = Loc.GetString("adt-arena-tanks-clear");
                break;
            case ADTArenaTanksPhase.GameOver when state.Versus && state.Winner is { } winner:
                banner = Loc.GetString("adt-arena-tanks-match-won", ("side", ADTArenaTeams.SideName(winner)));
                color = ADTArenaTeams.GetColor(winner);
                break;
            case ADTArenaTanksPhase.GameOver:
                banner = Loc.GetString("adt-arena-tanks-game-over");
                color = ADTArenaTeams.GetColor(ADTArenaTeam.Red);
                break;
        }

        if (banner == null)
            return;

        var bannerSize = handle.GetDimensions(_big, banner, scale);
        var plate = new UIBox2(
            center.X - bannerSize.X / 2f - 18f * scale,
            center.Y - bannerSize.Y / 2f - 10f * scale,
            center.X + bannerSize.X / 2f + 18f * scale,
            center.Y + bannerSize.Y / 2f + 10f * scale);

        handle.DrawRect(plate, Color.Black.WithAlpha(0.75f));
        handle.DrawString(_big, new Vector2(center.X - bannerSize.X / 2f, center.Y - bannerSize.Y / 2f), banner, scale, color);
    }
}
