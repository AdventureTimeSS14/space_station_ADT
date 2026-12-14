using Content.Server.ADT.Salvage.Systems;
using Content.Shared.ADT.Wendigo;
using Content.Shared.Damage.Systems;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Wendigo;

public sealed partial class ADTWendigoSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ADTWendigoAttacksSystem _attacks = default!;
    [Dependency] private ADTWendigoPortalSystem _portals = default!;
    [Dependency] private MegafaunaSystem _megafauna = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MovementSpeedModifierSystem _speed = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTWendigoComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<ADTWendigoComponent, MoveEvent>(OnMove);
        SubscribeLocalEvent<ADTWendigoComponent, DamageChangedEvent>(OnDamageChanged);
        SubscribeLocalEvent<ADTWendigoComponent, MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<ADTWendigoComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
    }

    private void OnMapInit(Entity<ADTWendigoComponent> ent, ref MapInitEvent args)
    {
        var coords = _transform.GetMapCoordinates(ent);
        if (coords.MapId != MapId.Nullspace)
            ent.Comp.StartingCoords = coords;

        ent.Comp.NextScreamTime = _timing.CurTime + ent.Comp.ScreamCooldown;
        ent.Comp.NextStompTime = _timing.CurTime + ent.Comp.StompCooldown;
    }

    private void OnMove(Entity<ADTWendigoComponent> ent, ref MoveEvent args)
    {
        if (_mobState.IsDead(ent) || args.OldPosition == args.NewPosition)
            return;

        if (_timing.CurTime < ent.Comp.NextStompTime)
            return;

        ent.Comp.NextStompTime = _timing.CurTime + ent.Comp.StompCooldown;
        _attacks.Slam(ent, ent.Comp.StompRange, ent.Comp.StompStepDelay, ent.Comp.StompThrowDistance);
    }

    private void OnDamageChanged(Entity<ADTWendigoComponent> ent, ref DamageChangedEvent args)
    {
        if (_mobState.IsDead(ent))
            return;

        UpdateEnraged(ent);
    }

    public void UpdateEnraged(Entity<ADTWendigoComponent> ent)
    {
        var max = _megafauna.GetMaxHealth(ent);
        var hp = _megafauna.GetHealth(ent);
        var enraged = max > 0f && hp <= max * ent.Comp.EnrageHealthFraction;

        if (ent.Comp.Enraged == enraged)
            return;

        ent.Comp.Enraged = enraged;
        _speed.RefreshMovementSpeedModifiers(ent.Owner);
    }

    private void OnRefreshSpeed(Entity<ADTWendigoComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (_timing.CurTime < ent.Comp.ImmobilizedUntil)
        {
            args.ModifySpeed(0f, 0f);
            return;
        }

        if (ent.Comp.Enraged)
            args.ModifySpeed(ent.Comp.EnrageSpeedMultiplier, ent.Comp.EnrageSpeedMultiplier);
    }

    public void Immobilize(Entity<ADTWendigoComponent> ent, TimeSpan duration)
    {
        var until = _timing.CurTime + duration;
        if (until <= ent.Comp.ImmobilizedUntil)
            return;

        ent.Comp.ImmobilizedUntil = until;
        _speed.RefreshMovementSpeedModifiers(ent.Owner);
        _megafauna.Schedule(ent, duration, () => _speed.RefreshMovementSpeedModifiers(ent.Owner));
    }

    private void OnMobStateChanged(Entity<ADTWendigoComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState == MobState.Alive)
        {
            ent.Comp.ImmobilizedUntil = TimeSpan.Zero;
            _speed.RefreshMovementSpeedModifiers(ent.Owner);
            return;
        }

        if (args.NewMobState != MobState.Dead)
            return;

        ent.Comp.ImmobilizedUntil = TimeSpan.Zero;
        _speed.RefreshMovementSpeedModifiers(ent.Owner);

        var coords = _transform.GetMoverCoordinates(ent);
        _megafauna.ClearSchedule(ent);
        _popup.PopupCoordinates(Loc.GetString("adt-wendigo-death", ("wendigo", ent.Owner)), coords, PopupType.LargeCaution);
        _audio.PlayPvs(ent.Comp.DeathSound, coords);
        _portals.SpawnExitPortal(ent.Comp.ExitPortalProto, ent.Comp.StartingCoords ?? _transform.GetMapCoordinates(ent));
    }
}
