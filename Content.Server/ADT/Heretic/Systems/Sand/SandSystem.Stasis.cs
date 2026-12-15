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
using Content.Shared.StatusEffectNew.Components;
using Content.Shared.Stunnable;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Heretic.Systems;

public sealed partial class SandSystem
{
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedSolutionContainerSystem _solutions = default!;

    private static readonly TimeSpan DispelCheckInterval = TimeSpan.FromSeconds(0.5);

    private readonly List<EntityUid> _dispelled = new();
    private TimeSpan _nextDispelCheck;

    private void InitializeStasis()
    {
        SubscribeLocalEvent<SandStasisStatusEffectComponent, StatusEffectAppliedEvent>(OnStasisApplied);
        SubscribeLocalEvent<SandStasisStatusEffectComponent, StatusEffectRemovedEvent>(OnStasisRemoved);

        SubscribeLocalEvent<SandStasisComponent, PullAttemptEvent>(OnStasisPull);
        SubscribeLocalEvent<SandStasisComponent, MobStateChangedEvent>(OnStasisMobState);
        SubscribeLocalEvent<SandStasisComponent, EntParentChangedMessage>(OnStasisParentChanged);
        SubscribeLocalEvent<SandStasisComponent, AttackedEvent>(OnStasisAttacked);
        SubscribeLocalEvent<SandStasisComponent, InteractHandEvent>(OnStasisInteract);
        SubscribeLocalEvent<SandStasisComponent, SandShakeStasisDoAfterEvent>(OnShakeStasisDoAfter);
        SubscribeLocalEvent<SandComponent, MobStateChangedEvent>(OnHereticMobState);
    }

    public bool TryGetStasisImmunity(EntityUid target, EntProtoId immunityStatus, out TimeSpan remaining)
    {
        remaining = TimeSpan.Zero;
        if (!StatusNew.TryGetTime(target, immunityStatus, out var time) || time.EndEffectTime is not { } end)
            return false;

        remaining = end - Timing.CurTime;
        return remaining > TimeSpan.Zero;
    }

    public void QueueStasis(EntityUid heretic, EntityUid target, float range, TimeSpan telegraph, TimeSpan duration, EntProtoId status, EntProtoId sealEffect)
    {
        var pending = EnsureComp<SandStasisPendingComponent>(target);
        pending.Heretic = heretic;
        pending.ApplyAt = Timing.CurTime + telegraph;
        pending.Origin = Xform.GetMapCoordinates(target);
        pending.Range = range;
        pending.Duration = duration;
        pending.Status = status;
        pending.SealEffect = sealEffect;
    }

    private void UpdateStasis()
    {
        var now = Timing.CurTime;

        var pending = EntityQueryEnumerator<SandStasisPendingComponent>();
        while (pending.MoveNext(out var uid, out var comp))
        {
            if (now < comp.ApplyAt)
                continue;

            RemCompDeferred<SandStasisPendingComponent>(uid);
            ApplyPendingStasis(uid, comp);
        }

        if (now < _nextDispelCheck)
            return;

        _nextDispelCheck = now + DispelCheckInterval;

        _dispelled.Clear();
        var query = EntityQueryEnumerator<SandStasisComponent, BloodstreamComponent>();
        while (query.MoveNext(out var uid, out _, out var blood))
        {
            if (!StatusNew.TryEffectsWithComp<SandStasisStatusEffectComponent>(uid, out var effects) ||
                !_solutions.ResolveSolution(uid, blood.BloodSolutionName, ref blood.BloodSolution, out var solution))
                continue;

            foreach (var effect in effects)
            {
                if (solution.GetTotalPrototypeQuantity(effect.Comp1.DispelReagent) <= 0)
                    continue;

                _dispelled.Add(uid);
                break;
            }
        }

        foreach (var uid in _dispelled)
        {
            RemoveStasis(uid);
        }
    }

    private void ApplyPendingStasis(EntityUid target, SandStasisPendingComponent pending)
    {
        var heretic = pending.Heretic;
        if (TerminatingOrDeleted(heretic) || TerminatingOrDeleted(target) ||
            !CanUse(heretic) || MobStateSystem.IsDead(target) || !CanAffect(target) ||
            !LineClear(heretic, target, pending.Range) ||
            !SameTile(Xform.GetMapCoordinates(target), pending.Origin))
            return;

        if (!StatusNew.TryAddStatusEffectDuration(target, pending.Status, pending.Duration))
            return;

        var stasis = EnsureComp<SandStasisComponent>(target);
        stasis.Heretic = heretic;
        Dirty(target, stasis);
        Spawn(pending.SealEffect, Transform(target).Coordinates);
    }

    private static bool SameTile(MapCoordinates a, MapCoordinates b)
    {
        return a.MapId == b.MapId &&
               MathF.Floor(a.Position.X) == MathF.Floor(b.Position.X) &&
               MathF.Floor(a.Position.Y) == MathF.Floor(b.Position.Y);
    }

    private void OnStasisApplied(Entity<SandStasisStatusEffectComponent> ent, ref StatusEffectAppliedEvent args)
    {
        if (!TryComp(ent, out StatusEffectComponent? status) || status.EndEffectTime is not { } paralyzeUntil)
            return;

        var remaining = paralyzeUntil - Timing.CurTime;
        if (remaining <= TimeSpan.Zero)
            return;

        var hadStun = StatusNew.TryGetTime(args.Target, SharedStunSystem.StunId, out var stunTime);
        if (hadStun)
            ent.Comp.PreviousStunEnd = stunTime.EndEffectTime;

        if (!StatusNew.TryUpdateStatusEffectDuration(args.Target, SharedStunSystem.StunId, out var stunEffect, remaining))
        {
            RemoveStasis(args.Target);
            return;
        }

        ent.Comp.GrantedStun = !hadStun;
        ent.Comp.StunEffect = stunEffect;
        ent.Comp.StartedAt = Timing.CurTime;

        if (!HasComp<GodmodeComponent>(args.Target))
        {
            AddComp<GodmodeComponent>(args.Target);
            ent.Comp.GrantedGodmode = true;
        }
    }

    private void OnStasisRemoved(Entity<SandStasisStatusEffectComponent> ent, ref StatusEffectRemovedEvent args)
    {
        var target = args.Target;
        if (TerminatingOrDeleted(target))
            return;

        if (ent.Comp.GrantedGodmode)
            RemComp<GodmodeComponent>(target);

        RestoreStun(target, ent.Comp);

        if (ent.Comp.StartedAt == TimeSpan.Zero)
            return;

        var held = (Timing.CurTime - ent.Comp.StartedAt).TotalSeconds;
        var immunity = TimeSpan.FromSeconds(held * ent.Comp.ImmunityPerSecond);
        if (immunity < ent.Comp.MinImmunity)
            immunity = ent.Comp.MinImmunity;
        else if (immunity > ent.Comp.MaxImmunity)
            immunity = ent.Comp.MaxImmunity;

        StatusNew.TryAddStatusEffectDuration(target, ent.Comp.ImmunityStatus, immunity);
    }

    private void RestoreStun(EntityUid target, SandStasisStatusEffectComponent stasis)
    {
        if (stasis.StunEffect is not { } stunEffect ||
            !StatusNew.TryGetStatusEffect(target, SharedStunSystem.StunId, out var currentStun) ||
            currentStun != stunEffect)
            return;

        if (stasis.GrantedStun || stasis.PreviousStunEnd is { } previousEnd && previousEnd <= Timing.CurTime)
        {
            StatusNew.TryRemoveStatusEffect(target, SharedStunSystem.StunId);
            return;
        }

        if (stasis.PreviousStunEnd is { } restoreEnd)
            StatusNew.TrySetTime(target, SharedStunSystem.StunId, restoreEnd);
        else
            StatusNew.TrySetStatusEffectDuration(target, SharedStunSystem.StunId, (TimeSpan?) null);
    }

    private void RemoveStasis(EntityUid target)
    {
        if (!StatusNew.TryEffectsWithComp<SandStasisStatusEffectComponent>(target, out var effects))
            return;

        foreach (var effect in effects)
        {
            if (Prototype(effect) is { } proto)
                StatusNew.TryRemoveStatusEffect(target, proto.ID);
        }
    }

    private void OnStasisPull(Entity<SandStasisComponent> ent, ref PullAttemptEvent args)
    {
        if (args.PulledUid == ent.Owner && args.PullerUid != ent.Comp.Heretic)
            args.Cancelled = true;
    }

    private void OnStasisMobState(Entity<SandStasisComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState == MobState.Dead)
            RemoveStasis(ent);
    }

    private void OnStasisParentChanged(Entity<SandStasisComponent> ent, ref EntParentChangedMessage args)
    {
        if (args.OldMapId is { } oldMap && Exists(oldMap) && Transform(oldMap).MapID != Transform(ent).MapID)
            RemoveStasis(ent);
    }

    private void OnStasisAttacked(Entity<SandStasisComponent> ent, ref AttackedEvent args)
    {
        if (!HasComp<HolyDamageComponent>(args.Used))
            return;

        RemoveStasis(ent);
        _popup.PopupEntity(Loc.GetString("sand-stasis-holy-dispel"), ent, args.User);
    }

    private void OnStasisInteract(Entity<SandStasisComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, args.User, ent.Comp.ShakeTime, new SandShakeStasisDoAfterEvent(), ent, ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
        });
    }

    private void OnShakeStasisDoAfter(Entity<SandStasisComponent> ent, ref SandShakeStasisDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;
        RemoveStasis(ent);
        _popup.PopupEntity(Loc.GetString("sand-stasis-shake-dispel"), ent, args.User);
    }

    private void OnHereticMobState(Entity<SandComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead)
            return;

        _dispelled.Clear();
        var query = EntityQueryEnumerator<SandStasisComponent>();
        while (query.MoveNext(out var uid, out var stasis))
        {
            if (stasis.Heretic == ent.Owner)
                _dispelled.Add(uid);
        }

        foreach (var uid in _dispelled)
        {
            RemoveStasis(uid);
        }
    }
}
