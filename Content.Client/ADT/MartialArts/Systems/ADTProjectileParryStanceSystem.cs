using Content.Client.ADT.MartialArts.Overlays;
using Content.Shared.ADT.MartialArts;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.Player;
using Robust.Shared.Player;

namespace Content.Client.ADT.MartialArts;

public sealed class ADTProjectileParryStanceSystem : EntitySystem
{
    [Dependency] private readonly IClyde _clyde = default!;
    [Dependency] private readonly IInputManager _input = default!;
    [Dependency] private readonly IOverlayManager _overlays = default!;
    [Dependency] private readonly IPlayerManager _player = default!;
    [Dependency] private readonly SharedMartialArtsSystem _martialArts = default!;

    private ADTProjectileParryStanceOverlay _overlay = default!;
    private bool _held;

    public override void Initialize()
    {
        base.Initialize();

        _overlay = new ADTProjectileParryStanceOverlay();
        _input.FirstChanceOnKeyEvent += OnKeyEvent;
        _clyde.OnWindowFocused += OnWindowFocused;

        SubscribeLocalEvent<LocalPlayerDetachedEvent>(OnPlayerDetached);
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _input.FirstChanceOnKeyEvent -= OnKeyEvent;
        _clyde.OnWindowFocused -= OnWindowFocused;
        _overlays.RemoveOverlay(_overlay);
    }

    private void OnKeyEvent(KeyEventArgs args, KeyEventType type)
    {
        if (args.Key != Keyboard.Key.Control)
            return;

        if (type == KeyEventType.Down)
            SetHeld(true);
        else if (type == KeyEventType.Up)
            SetHeld(false);
    }

    private void OnWindowFocused(WindowFocusedEventArgs args)
    {
        if (!args.Focused)
            SetHeld(false);
    }

    private void OnPlayerDetached(LocalPlayerDetachedEvent args)
    {
        _held = false;
        _overlays.RemoveOverlay(_overlay);
    }

    private void SetHeld(bool held)
    {
        if (_held == held)
            return;

        if (held
            && (_player.LocalEntity is not { } user || !_martialArts.HasActiveParry(user)))
            return;

        _held = held;
        RaisePredictiveEvent(new ADTProjectileParryStanceEvent(held));

        if (held)
            _overlays.AddOverlay(_overlay);
        else
            _overlays.RemoveOverlay(_overlay);
    }
}
