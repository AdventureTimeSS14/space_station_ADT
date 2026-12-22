using Content.Server.Power.EntitySystems;
using Content.Server.Shuttles.Systems;
using Content.Shared.ADT.Shuttles.Components;
using Content.Shared.ADT.Shuttles.Events;
using Content.Shared.ADT.Shuttles.Systems;
using Content.Shared.Eye;
using Content.Shared.Popups;
using Content.Shared.Power;
using Content.Shared.Shuttles.Components;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map.Components;

namespace Content.Server.ADT.Shuttles.Systems;

public sealed partial class ADTGridCloakSystem : SharedADTGridCloakSystem
{
    private const IFFFlags HiddenFlags = IFFFlags.Hide | IFFFlags.HideLabel;

    [Dependency] private PowerReceiverSystem _power = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private ShuttleSystem _shuttle = default!;
    [Dependency] private VisibilitySystem _visibility = default!;

    private readonly List<EntityUid> _transitions = new();
    private readonly List<EntityUid> _hiddenGrids = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTGridCloakComponent, ComponentShutdown>(OnCloakShutdown);

        SubscribeLocalEvent<ADTGridCloakConsoleComponent, ADTGridCloakToggleMessage>(OnToggleMessage);
        SubscribeLocalEvent<ADTGridCloakConsoleComponent, PowerChangedEvent>(OnConsolePowerChanged);
        SubscribeLocalEvent<ADTGridCloakConsoleComponent, AnchorStateChangedEvent>(OnConsoleAnchorChanged);
        SubscribeLocalEvent<ADTGridCloakConsoleComponent, EntParentChangedMessage>(OnConsoleParentChanged);
        SubscribeLocalEvent<ADTGridCloakConsoleComponent, ComponentShutdown>(OnConsoleShutdown);

        SubscribeLocalEvent<AutoShootGunComponent, GunShotEvent>(OnShuttleGunShot);

        InitializeViewers();
        InitializeStreaming();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_transitions.Count > 0)
            UpdateTransitions();

        if (_leaving.Count > 0)
            UpdateLeaving();

        if (_streaming.Count > 0)
            UpdateStreams();
    }

    public void BreakCloak(EntityUid source)
    {
        if (Transform(source).GridUid is not { } grid ||
            !TryComp<ADTGridCloakComponent>(grid, out var cloak))
        {
            return;
        }

        StopCloak((grid, cloak));
    }

    private void OnToggleMessage(Entity<ADTGridCloakConsoleComponent> ent, ref ADTGridCloakToggleMessage args)
    {
        if (args.Enabled)
            TryStartCloak(ent, args.Actor);
        else
            BreakCloak(ent);
    }

    private void OnConsolePowerChanged(Entity<ADTGridCloakConsoleComponent> ent, ref PowerChangedEvent args)
    {
        if (!args.Powered)
            ReleaseCloak(ent);
    }

    private void OnConsoleAnchorChanged(Entity<ADTGridCloakConsoleComponent> ent, ref AnchorStateChangedEvent args)
    {
        if (!args.Anchored)
            ReleaseCloak(ent);
    }

    private void OnConsoleParentChanged(Entity<ADTGridCloakConsoleComponent> ent, ref EntParentChangedMessage args)
    {
        if (ent.Comp.CloakedGrid is { } grid && args.Transform.ParentUid != grid)
            ReleaseCloak(ent);
    }

    private void OnConsoleShutdown(Entity<ADTGridCloakConsoleComponent> ent, ref ComponentShutdown args)
    {
        ReleaseCloak(ent);
    }

    private void OnShuttleGunShot(Entity<AutoShootGunComponent> ent, ref GunShotEvent args)
    {
        BreakCloak(ent);
    }

    private void OnCloakShutdown(Entity<ADTGridCloakComponent> ent, ref ComponentShutdown args)
    {
        _transitions.Remove(ent);
        ClearViewers(ent);
        ClearConsole(ent);

        if (TerminatingOrDeleted(ent))
        {
            _hiddenGrids.Remove(ent);
            return;
        }

        RestoreFlags(ent);
        ShowGrid(ent);
    }

    private bool TryStartCloak(Entity<ADTGridCloakConsoleComponent> console, EntityUid user)
    {
        var xform = Transform(console);
        if (!xform.Anchored || !_power.IsPowered(console))
            return false;

        if (xform.GridUid is not { } grid ||
            HasComp<MapComponent>(grid) ||
            !TryComp<MapGridComponent>(grid, out var mapGrid))
        {
            _popup.PopupEntity(Loc.GetString("grid-cloak-refused-grid"), console, user);
            return false;
        }

        var cloak = EnsureComp<ADTGridCloakComponent>(grid);
        if (cloak.Phase != ADTGridCloakPhase.None || Timing.CurTime < cloak.NextUse)
            return false;

        if (_map.GetFilledTileCount((grid, mapGrid)) > console.Comp.MaxTiles)
        {
            _popup.PopupEntity(Loc.GetString("grid-cloak-refused-size"), console, user);
            return false;
        }

        cloak.CloakTime = console.Comp.CloakTime;
        cloak.DecloakTime = console.Comp.DecloakTime;
        cloak.RevealDelay = console.Comp.RevealDelay;
        cloak.RevealTime = console.Comp.RevealTime;
        cloak.ConcealTime = console.Comp.ConcealTime;
        cloak.Cooldown = console.Comp.Cooldown;
        cloak.Console = console;
        console.Comp.CloakedGrid = grid;

        var currentFlags = CompOrNull<IFFComponent>(grid)?.Flags ?? IFFFlags.None;
        cloak.AddedFlags = HiddenFlags & ~currentFlags;
        _shuttle.AddIFFFlag(grid, HiddenFlags);

        AddCurrentViewers((grid, cloak));
        SetPhase((grid, cloak), ADTGridCloakPhase.Cloaking, Timing.CurTime);
        _transitions.Add(grid);
        _audio.PlayPvs(console.Comp.CloakSound, console);
        return true;
    }

    private void ReleaseCloak(Entity<ADTGridCloakConsoleComponent> console)
    {
        if (console.Comp.CloakedGrid is not { } grid)
            return;

        console.Comp.CloakedGrid = null;

        if (TerminatingOrDeleted(grid) || !TryComp<ADTGridCloakComponent>(grid, out var cloak))
            return;

        StopCloak((grid, cloak));
    }

    private void StopCloak(Entity<ADTGridCloakComponent> grid)
    {
        if (grid.Comp.Phase is not (ADTGridCloakPhase.Cloaking or ADTGridCloakPhase.Cloaked))
            return;

        var visibility = GetPhaseVisibility(grid.Comp);
        var skipped = visibility > 0f
            ? DecloakDelayFraction + (1f - DecloakDelayFraction) * visibility
            : 0f;
        var start = Timing.CurTime - TimeSpan.FromSeconds(grid.Comp.DecloakTime * skipped);

        if (grid.Comp.Console is { } console &&
            !TerminatingOrDeleted(console) &&
            TryComp<ADTGridCloakConsoleComponent>(console, out var consoleComp))
        {
            _audio.PlayPvs(consoleComp.DecloakSound, console);
        }

        grid.Comp.NextUse = start + TimeSpan.FromSeconds(grid.Comp.DecloakTime) + grid.Comp.Cooldown;
        ClearConsole(grid);
        RestoreFlags(grid);
        SetPhase(grid, ADTGridCloakPhase.Decloaking, start);

        if (_hiddenGrids.Contains(grid))
            StreamToOutsiders(grid);

        if (!_transitions.Contains(grid))
            _transitions.Add(grid);
    }

    private void UpdateTransitions()
    {
        for (var i = _transitions.Count - 1; i >= 0; i--)
        {
            var uid = _transitions[i];
            if (!TryComp<ADTGridCloakComponent>(uid, out var cloak))
            {
                _transitions.RemoveAt(i);
                continue;
            }

            var duration = cloak.Phase == ADTGridCloakPhase.Cloaking
                ? cloak.CloakTime
                : cloak.DecloakTime;

            if (GetElapsed(cloak.PhaseStart) < duration)
                continue;

            _transitions.RemoveAt(i);

            if (cloak.Phase == ADTGridCloakPhase.Cloaking)
            {
                HideGrid(uid);
                SetPhase((uid, cloak), ADTGridCloakPhase.Cloaked, Timing.CurTime);
                continue;
            }

            ShowGrid(uid);
            ClearViewers(uid);
            SetPhase((uid, cloak), ADTGridCloakPhase.None, Timing.CurTime);
        }
    }

    private void HideGrid(EntityUid grid)
    {
        _visibility.AddLayer(grid, (ushort) VisibilityFlags.ShuttleCloak);

        if (!_hiddenGrids.Contains(grid))
            _hiddenGrids.Add(grid);
    }

    private void ShowGrid(EntityUid grid)
    {
        if (_hiddenGrids.Remove(grid))
            _visibility.RemoveLayer(grid, (ushort) VisibilityFlags.ShuttleCloak);
    }

    private void RestoreFlags(Entity<ADTGridCloakComponent> grid)
    {
        if (grid.Comp.AddedFlags == IFFFlags.None)
            return;

        _shuttle.RemoveIFFFlag(grid, grid.Comp.AddedFlags);
        grid.Comp.AddedFlags = IFFFlags.None;
    }

    private void ClearConsole(Entity<ADTGridCloakComponent> grid)
    {
        if (TryComp<ADTGridCloakConsoleComponent>(grid.Comp.Console, out var console))
            console.CloakedGrid = null;

        grid.Comp.Console = null;
    }

    private void SetPhase(Entity<ADTGridCloakComponent> grid, ADTGridCloakPhase phase, TimeSpan start)
    {
        grid.Comp.Phase = phase;
        grid.Comp.PhaseStart = start;
        Dirty(grid);
    }
}
