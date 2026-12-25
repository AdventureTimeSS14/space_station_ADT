using System.Numerics;
using Content.Client.ADT.Arena;
using Content.Client.ADT.Arena.Delta.Engine;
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

public sealed class OsArenaDeltaView : Control
{
    [Dependency] private IPlayerManager _player = default!;

    private static readonly BoundKeyFunction[] SlotKeys =
    {
        ContentKeyFunctions.Hotbar1,
        ContentKeyFunctions.Hotbar2,
        ContentKeyFunctions.Hotbar3,
        ContentKeyFunctions.Hotbar4,
        ContentKeyFunctions.Hotbar5,
        ContentKeyFunctions.Hotbar6,
        ContentKeyFunctions.Hotbar7,
    };

    private readonly OsContext _context;
    private readonly ADTArenaDeltaSystem _delta;
    private readonly Font _font;
    private readonly Font _big;

    private const float MouseSensitivity = 22f;
    private const float EdgeSpeed = 1500f;
    private const float EdgeZone = 0.12f;

    private ADTArenaDeltaInput _input;
    private bool _firePressed;
    private bool _usePressed;
    private bool _mouseLook;
    private bool _suppressClick;
    private bool _hovered;
    private float _mouseDelta;
    private Vector2 _cursor;
    private UIBox2 _screen;

    public OsArenaDeltaView(OsContext context)
    {
        IoCManager.InjectDependencies(this);

        _context = context;
        _delta = context.Entities.System<ADTArenaDeltaSystem>();
        _font = OsStyle.CreateBoldFont(context.Cache, 13);
        _big = OsStyle.CreateBoldFont(context.Cache, 26);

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
            if (!_context.Entities.TryGetComponent<ADTArenaDeltaComponent>(_context.Owner, out var state))
                return false;

            return _delta.IsPlayer(state);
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
        _input = default;
        _firePressed = false;
        _usePressed = false;
        _suppressClick = false;
        SetMouseLook(false);
    }

    private void SetMouseLook(bool enabled)
    {
        _mouseLook = enabled;
        _mouseDelta = 0;
        DefaultCursorShape = enabled ? CursorShape.Crosshair : CursorShape.Arrow;
    }

    protected override void MouseEntered()
    {
        base.MouseEntered();

        _hovered = true;
    }

    protected override void MouseExited()
    {
        base.MouseExited();

        _hovered = false;
        SetMouseLook(false);
    }

    protected override void MouseMove(GUIMouseMoveEventArgs args)
    {
        base.MouseMove(args);

        _cursor = args.RelativePixelPosition;

        if (_mouseLook)
            _mouseDelta += args.Relative.X;
    }

    private static bool IsClick(BoundKeyFunction function)
    {
        return function == EngineKeyFunctions.UIClick || function == EngineKeyFunctions.Use || function == ContentKeyFunctions.AltActivateItemInWorld;
    }

    private bool IsPilot()
    {
        return _context.Entities.TryGetComponent<ADTArenaDeltaComponent>(_context.Owner, out var state) && _delta.IsPilot(state);
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);

        if (args.Handled)
            return;

        if (_mouseLook && (args.Function == EngineKeyFunctions.CloseModals || args.Function == ContentKeyFunctions.EscapeContext || args.Function == EngineKeyFunctions.TextReleaseFocus))
        {
            SetMouseLook(false);
            args.Handle();
            return;
        }

        if (IsClick(args.Function))
        {
            args.Handle();

            if (_suppressClick)
                return;

            if (!_mouseLook && IsPilot() && _screen.Contains(args.RelativePixelPosition))
            {
                SetMouseLook(true);
                _suppressClick = true;
                return;
            }

            if (!_input.Fire)
                _firePressed = true;

            _input.Fire = true;
            return;
        }

        if (Press(args.Function, true))
            args.Handle();
    }

    protected override void KeyBindUp(GUIBoundKeyEventArgs args)
    {
        base.KeyBindUp(args);

        if (args.Handled)
            return;

        if (IsClick(args.Function))
        {
            _suppressClick = false;
            _input.Fire = false;
            args.Handle();
            return;
        }

        if (Press(args.Function, false))
            args.Handle();
    }

    private bool Press(BoundKeyFunction function, bool down)
    {
        if (function == ContentKeyFunctions.Arcade1)
        {
            if (down && !_input.Fire)
                _firePressed = true;

            _input.Fire = down;
            return true;
        }

        if (function == ContentKeyFunctions.Arcade2 || function == ContentKeyFunctions.ActivateItemInWorld)
        {
            if (down && !_input.Use)
                _usePressed = true;

            _input.Use = down;
            return true;
        }

        if (function == ContentKeyFunctions.Arcade3)
        {
            if (down)
                _input.NextWeapon = true;

            return true;
        }

        if (function == EngineKeyFunctions.MoveUp || function == ContentKeyFunctions.ArcadeUp)
        {
            _input.Forward = down;
            return true;
        }

        if (function == EngineKeyFunctions.MoveDown || function == ContentKeyFunctions.ArcadeDown)
        {
            _input.Back = down;
            return true;
        }

        if (function == EngineKeyFunctions.MoveLeft)
        {
            _input.StrafeLeft = down;
            return true;
        }

        if (function == EngineKeyFunctions.MoveRight)
        {
            _input.StrafeRight = down;
            return true;
        }

        if (function == ContentKeyFunctions.ArcadeLeft)
        {
            _input.TurnLeft = down;
            return true;
        }

        if (function == ContentKeyFunctions.ArcadeRight)
        {
            _input.TurnRight = down;
            return true;
        }

        for (var i = 0; i < SlotKeys.Length; i++)
        {
            if (function != SlotKeys[i])
                continue;

            if (down)
                _input.Slot = i + 1;

            return true;
        }

        return false;
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        if (!_context.Entities.TryGetComponent<ADTArenaDeltaComponent>(_context.Owner, out var state))
            return;

        var console = (_context.Owner, state);
        var view = _delta.GetView(console);
        view.Audible = true;

        var pressed = _firePressed || _usePressed;
        _firePressed = false;
        _usePressed = false;

        var mouseDelta = _mouseDelta;
        _mouseDelta = 0;

        if (!_delta.IsPilot(state))
        {
            if (_mouseLook)
                SetMouseLook(false);

            if (pressed && state.Pilot == null)
                _context.Send(new ADTArenaDeltaClaimMessage());

            return;
        }

        _input.MouseTurn = _mouseLook ? -mouseDelta * MouseSensitivity : 0f;
        _input.EdgeTurn = _mouseLook && _hovered ? EdgeTurn() : 0f;

        if (pressed && _input.Fire && view.Game is { Phase: DeltaPhase.Finished })
        {
            _context.Send(new ADTArenaDeltaRestartMessage());
            return;
        }

        if (_delta.PilotStep(console, _input, args.DeltaSeconds) is { } message)
        {
            _input.NextWeapon = false;
            _input.Slot = 0;
            _context.Send(message);
        }
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        var size = (Vector2) PixelSize;
        handle.DrawRect(new UIBox2(Vector2.Zero, size), Color.Black);

        if (!_context.Entities.TryGetComponent<ADTArenaDeltaComponent>(_context.Owner, out var state))
            return;

        var view = _delta.GetView((_context.Owner, state));
        var scale = UIScale;
        var margin = 12f * scale;
        var available = size - new Vector2(margin * 2f, margin * 2f + 40f * scale);
        var screen = FitScreen(available);
        var origin = new Vector2((size.X - screen.X) / 2f, margin);
        _screen = UIBox2.FromDimensions(origin, screen);

        if (view.Texture is { } texture)
            handle.DrawTextureRect(texture, UIBox2.FromDimensions(origin, screen));

        if (view.Error is { } error)
        {
            DrawCentered(handle, _big, Loc.GetString(error), origin + screen / 2f, scale, Color.White);
            return;
        }

        var game = view.Game;

        if (game == null)
            return;

        var player = game.Player;

        if (player.MessageTics > 0 && player.Message is { } key && game.Phase == DeltaPhase.Playing)
            handle.DrawString(_font, origin + new Vector2(6f, 4f) * scale, Loc.GetString(key), scale, Color.FromHex("#e8d48a"));

        if (!view.Synced && view.Simulated == 0)
            DrawCentered(handle, _big, Loc.GetString("adt-arena-delta-loading"), origin + screen / 2f, scale, Color.White);
        else if (game.Phase == DeltaPhase.Intermission)
            DrawIntermission(handle, game, origin, screen, scale);
        else if (game.Phase == DeltaPhase.Finished)
            DrawCentered(handle, _big, Loc.GetString("adt-arena-delta-finished"), origin + screen / 2f, scale, Color.FromHex("#e8d48a"));
        else if (player.Dead && _delta.IsPilot(state))
            DrawCentered(handle, _font, Loc.GetString("adt-arena-delta-dead"), origin + new Vector2(screen.X / 2f, screen.Y * 0.35f), scale, Color.White);

        var status = StatusLine(state, game);
        var statusPosition = new Vector2(origin.X, origin.Y + screen.Y + 6f * scale);
        handle.DrawString(_font, statusPosition, status, scale, Color.FromHex("#b8b8b8"));

        if (!_delta.IsPilot(state) || game.Phase != DeltaPhase.Playing)
            return;

        var hint = Loc.GetString(_mouseLook ? "adt-arena-delta-mouse-release" : "adt-arena-delta-mouse-grab");
        handle.DrawString(_font, statusPosition + new Vector2(0f, 18f * scale), hint, scale, Color.FromHex("#8a8a8a"));
    }

    private float EdgeTurn()
    {
        var zone = _screen.Width * EdgeZone;

        if (zone <= 0f)
            return 0f;

        var left = (_screen.Left + zone - _cursor.X) / zone;

        if (left > 0f)
            return Math.Min(left, 1f) * EdgeSpeed;

        var right = (_cursor.X - (_screen.Right - zone)) / zone;

        if (right > 0f)
            return -Math.Min(right, 1f) * EdgeSpeed;

        return 0f;
    }

    private static Vector2 FitScreen(Vector2 available)
    {
        var width = available.X;
        var height = width * 0.75f;

        if (height > available.Y)
        {
            height = available.Y;
            width = height / 0.75f;
        }

        return new Vector2(MathF.Floor(width), MathF.Floor(height));
    }

    private string StatusLine(ADTArenaDeltaComponent state, DeltaGame game)
    {
        if (_delta.IsPilot(state))
        {
            return game.Phase == DeltaPhase.Finished
                ? Loc.GetString("adt-arena-delta-restart")
                : Loc.GetString("adt-arena-delta-controls");
        }

        if (state.Pilot is not { } pilot || !_context.Entities.TryGetComponent<MetaDataComponent>(pilot, out var meta))
            return Loc.GetString("adt-arena-delta-claim");

        return Loc.GetString("adt-arena-delta-watching", ("name", meta.EntityName));
    }

    private void DrawIntermission(DrawingHandleScreen handle, DeltaGame game, Vector2 origin, Vector2 screen, float scale)
    {
        var player = game.Player;
        var lines = new[]
        {
            Loc.GetString("adt-arena-delta-level-done", ("map", game.Maps[game.MapIndex])),
            Loc.GetString("adt-arena-delta-kills", ("percent", Percent(player.Kills, game.TotalKills))),
            Loc.GetString("adt-arena-delta-items", ("percent", Percent(player.Items, game.TotalItems))),
            Loc.GetString("adt-arena-delta-secrets", ("percent", Percent(player.Secrets, game.TotalSecrets))),
            Loc.GetString("adt-arena-delta-time", ("seconds", game.LevelTime / DeltaGame.TicRate)),
        };

        var plate = UIBox2.FromDimensions(origin + screen * new Vector2(0.18f, 0.2f), screen * new Vector2(0.64f, 0.5f));
        handle.DrawRect(plate, Color.Black.WithAlpha(0.8f));

        var y = plate.Top + 14f * scale;

        for (var i = 0; i < lines.Length; i++)
        {
            var font = i == 0 ? _big : _font;
            DrawCentered(handle, font, lines[i], new Vector2(plate.Center.X, y + handle.GetDimensions(font, lines[i], scale).Y / 2f), scale, i == 0 ? Color.FromHex("#e8d48a") : Color.White);
            y += (i == 0 ? 40f : 24f) * scale;
        }
    }

    private static int Percent(int value, int total)
    {
        return total <= 0 ? 100 : value * 100 / total;
    }

    private static void DrawCentered(DrawingHandleScreen handle, Font font, string text, Vector2 center, float scale, Color color)
    {
        var dimensions = handle.GetDimensions(font, text, scale);
        var position = center - dimensions / 2f;
        var plate = new UIBox2(position - new Vector2(10f, 6f) * scale, position + dimensions + new Vector2(10f, 6f) * scale);
        handle.DrawRect(plate, Color.Black.WithAlpha(0.7f));
        handle.DrawString(font, position, text, scale, color);
    }
}
