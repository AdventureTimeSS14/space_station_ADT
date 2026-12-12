using Content.Shared.ADT.Heretic.Common;
using Content.Shared.ADT.Heretic.Components;
using Content.Shared.ADT.HolyDamage;
using Content.Shared.Body.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Damage.Components;
using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Content.Shared.Mobs;
using Content.Shared.Movement.Pulling.Events;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stunnable;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Heretic.Systems;

public sealed partial class SandStatusEffectSystem : EntitySystem
{
    [Dependency] private readonly StatusEffectsSystem _status = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;
    [Dependency] private readonly SharedSolutionContainerSystem _solutions = default!;
    [Dependency] private readonly IGameTiming _timing = default!;

    private static readonly EntProtoId StasisStatus = "StatusEffectSandStasis";
    private static readonly TimeSpan HolyWaterCheckInterval = TimeSpan.FromSeconds(0.5);

    private TimeSpan _nextHolyWaterCheck;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SandStasisStatusEffectComponent, StatusEffectAppliedEvent>(OnStasisApply);
        SubscribeLocalEvent<SandStasisStatusEffectComponent, StatusEffectRemovedEvent>(OnStasisRemove);

        SubscribeLocalEvent<SandStasisComponent, PullAttemptEvent>(OnStasisPull);
        SubscribeLocalEvent<SandStasisComponent, MobStateChangedEvent>(OnStasisMobState);
        SubscribeLocalEvent<SandStasisComponent, EntParentChangedMessage>(OnStasisParentChanged);
        SubscribeLocalEvent<SandStasisComponent, AttackedEvent>(OnStasisAttacked);
        SubscribeLocalEvent<SandStasisComponent, InteractHandEvent>(OnStasisInteract);
        SubscribeLocalEvent<SandShakeStasisDoAfterEvent>(OnShakeStasisDoAfter);
        SubscribeLocalEvent<SandComponent, MobStateChangedEvent>(OnHereticMobState);

        SubscribeLocalEvent<SandDroughtComponent, GetDoAfterDelayMultiplierEvent>(OnDroughtDoAfter);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextHolyWaterCheck)
            return;

        _nextHolyWaterCheck = _timing.CurTime + HolyWaterCheckInterval;

        var cleansed = new List<EntityUid>();
        var query = EntityQueryEnumerator<SandStasisComponent, BloodstreamComponent>();
        while (query.MoveNext(out var uid, out _, out var blood))
        {
            if (!_solutions.ResolveSolution(uid, blood.BloodSolutionName, ref blood.BloodSolution, out var solution))
                continue;

            if (solution.GetTotalPrototypeQuantity("Holywater") <= 0)
                continue;

            cleansed.Add(uid);
        }

        foreach (var uid in cleansed)
        {
            _status.TryRemoveStatusEffect(uid, StasisStatus);
        }
    }

    private void OnStasisApply(Entity<SandStasisStatusEffectComponent> ent, ref StatusEffectAppliedEvent args)
    {
        if (!_status.TryGetTime(args.Target, StasisStatus, out var stasisTime) ||
            stasisTime.EndEffectTime is not { } paralyzeUntil)
        {
            _status.TryRemoveStatusEffect(args.Target, StasisStatus);
            return;
        }

        var remaining = paralyzeUntil - _timing.CurTime;
        if (remaining <= TimeSpan.Zero)
            return;

        var hadStun = _status.TryGetStatusEffect(args.Target, SharedStunSystem.StunId, out _);
        if (hadStun && _status.TryGetTime(args.Target, SharedStunSystem.StunId, out var stunTime))
            ent.Comp.PreviousStunEnd = stunTime.EndEffectTime;

        if (!_status.TryUpdateStatusEffectDuration(args.Target, SharedStunSystem.StunId, out var stunEffect, remaining))
        {
            _status.TryRemoveStatusEffect(args.Target, StasisStatus);
            return;
        }

        ent.Comp.GrantedStun = !hadStun;
        ent.Comp.StunEffect = stunEffect;
        ent.Comp.ParalyzeUntil = paralyzeUntil;

        if (!HasComp<GodmodeComponent>(args.Target))
        {
            EnsureComp<GodmodeComponent>(args.Target);
            ent.Comp.GrantedGodmode = true;
        }

        ent.Comp.StartedAt = _timing.CurTime;
    }

    private void OnStasisRemove(Entity<SandStasisStatusEffectComponent> ent, ref StatusEffectRemovedEvent args)
    {
        if (TerminatingOrDeleted(args.Target))
            return;

        if (ent.Comp.GrantedGodmode && HasComp<GodmodeComponent>(args.Target))
            RemComp<GodmodeComponent>(args.Target);

        if (ent.Comp.StunEffect is { } stunEffect &&
            _status.TryGetStatusEffect(args.Target, SharedStunSystem.StunId, out var currentStun) &&
            currentStun == stunEffect)
        {
            if (ent.Comp.GrantedStun || ent.Comp.PreviousStunEnd is { } previousEnd && previousEnd <= _timing.CurTime)
            {
                _status.TryRemoveStatusEffect(args.Target, SharedStunSystem.StunId);
            }
            else if (ent.Comp.PreviousStunEnd is { } restoreEnd)
            {
                _status.TrySetTime(args.Target, SharedStunSystem.StunId, restoreEnd);
            }
            else
            {
                _status.TrySetStatusEffectDuration(args.Target, SharedStunSystem.StunId, (TimeSpan?) null);
            }
        }

        if (ent.Comp.StartedAt == TimeSpan.Zero)
            return;

        var heldSeconds = Math.Max(0, (_timing.CurTime - ent.Comp.StartedAt).TotalSeconds);
        var immunity = TimeSpan.FromSeconds(Math.Clamp(heldSeconds * 6, 10, 60));
        EnsureComp<SandStasisImmunityComponent>(args.Target).Expires = _timing.CurTime + immunity;
    }

    private void OnStasisPull(Entity<SandStasisComponent> ent, ref PullAttemptEvent args)
    {
        if (args.PulledUid == ent.Owner && args.PullerUid != ent.Comp.Heretic)
            args.Cancelled = true;
    }

    private void OnStasisMobState(Entity<SandStasisComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState == MobState.Dead)
            _status.TryRemoveStatusEffect(ent.Owner, StasisStatus);
    }

    private void OnStasisParentChanged(Entity<SandStasisComponent> ent, ref EntParentChangedMessage args)
    {
        if (args.OldMapId is { } oldMap && Exists(oldMap) && Transform(oldMap).MapID != Transform(ent).MapID)
            _status.TryRemoveStatusEffect(ent.Owner, StasisStatus);
    }

    private void OnStasisAttacked(Entity<SandStasisComponent> ent, ref AttackedEvent args)
    {
        if (!HasComp<HolyDamageComponent>(args.Used) || !_status.TryRemoveStatusEffect(ent.Owner, StasisStatus))
            return;

        _popup.PopupEntity(Loc.GetString("sand-stasis-holy-dispel"), ent.Owner, args.User);
    }

    private void OnStasisInteract(Entity<SandStasisComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled || !_status.HasStatusEffect(ent.Owner, StasisStatus))
            return;

        args.Handled = true;
        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, args.User, TimeSpan.FromSeconds(2), new SandShakeStasisDoAfterEvent(), ent.Owner)
        {
            Broadcast = true,
            Target = ent.Owner,
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
            DistanceThreshold = 1.5f,
        });
    }

    private void OnShakeStasisDoAfter(SandShakeStasisDoAfterEvent args)
    {
        if (args.Cancelled || args.Target is not { } target || !_status.TryRemoveStatusEffect(target, StasisStatus))
            return;

        _popup.PopupEntity(Loc.GetString("sand-stasis-shake-dispel"), target, args.User);
    }

    private void OnHereticMobState(Entity<SandComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead)
            return;

        var held = new List<EntityUid>();
        var query = EntityQueryEnumerator<SandStasisComponent>();
        while (query.MoveNext(out var uid, out var stasis))
        {
            if (stasis.Heretic == ent.Owner)
                held.Add(uid);
        }

        foreach (var uid in held)
        {
            _status.TryRemoveStatusEffect(uid, StasisStatus);
        }
    }

    private void OnDroughtDoAfter(Entity<SandDroughtComponent> ent, ref GetDoAfterDelayMultiplierEvent args)
    {
        args.Multiplier *= 1.5f;
    }
}