using Content.Shared.ActionBlocker;
using Content.Shared.ADT.Body.Limbs;
using Content.Shared.ADT.Body.Necrosis;
using Content.Shared.Body;
using Content.Shared.Movement.Events;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Standing;
using Content.Shared.Stunnable;
using Robust.Shared.Timing;

namespace Content.Shared.ADT.Body.Legs;

public sealed class LegMobilitySystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private StandingStateSystem _standing = default!;
    [Dependency] private MovementSpeedModifierSystem _movement = default!;
    [Dependency] private SharedStunSystem _stun = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<LegOrganComponent, OrganGotInsertedEvent>(OnGotInserted);
        SubscribeLocalEvent<LegOrganComponent, OrganGotRemovedEvent>(OnGotRemoved);
        SubscribeLocalEvent<LegMobilityComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
        SubscribeLocalEvent<LegMobilityComponent, StandAttemptEvent>(OnStandAttempt);
        SubscribeLocalEvent<LegMobilityComponent, StandUpAttemptEvent>(OnStandUpAttempt);
        SubscribeLocalEvent<LegMobilityComponent, UpdateCanMoveEvent>(OnUpdateCanMove);
    }

    private void OnGotInserted(Entity<LegOrganComponent> ent, ref OrganGotInsertedEvent args)
    {
        if (_timing.ApplyingState || !HasComp<StandingStateComponent>(args.Target))
            return;

        var legs = EnsureComp<LegMobilityComponent>(args.Target);
        legs.Present |= ent.Comp.Part;
        Dirty(args.Target, legs);

        RefreshMobility(args.Target);

        if (!legs.ForcedDown || CantStand(legs) || TryComp<ADTLimbNecrosisComponent>(ent, out var necrosis) && necrosis.Dead)
            return;

        legs.ForcedDown = false;

        if (!RemComp<KnockedDownComponent>(args.Target))
            _standing.Stand(args.Target);
    }

    private void OnGotRemoved(Entity<LegOrganComponent> ent, ref OrganGotRemovedEvent args)
    {
        if (_timing.ApplyingState || LifeStage(args.Target) >= EntityLifeStage.Terminating)
            return;

        if (!TryComp<LegMobilityComponent>(args.Target, out var legs))
            return;

        legs.Present &= ~ent.Comp.Part;
        Dirty(args.Target, legs);

        if (CantStand(legs))
        {
            legs.ForcedDown = true;

            if (HasComp<CrawlerComponent>(args.Target))
                _stun.TryKnockdown(args.Target, null, autoStand: false, drop: false, force: true);
            else
                _standing.Down(args.Target, force: true);
        }

        RefreshMobility(args.Target);
    }

    private static bool CantStand(LegMobilityComponent legs)
    {
        return (Usable(legs) & (LegParts.LegLeft | LegParts.LegRight)) == 0;
    }

    private static LegParts Usable(LegMobilityComponent legs)
    {
        return legs.Present & ~legs.Disabled;
    }

    public void SetDisabled(EntityUid uid, LegParts disabled)
    {
        if (!TryComp<LegMobilityComponent>(uid, out var legs) || legs.Disabled == disabled)
            return;

        var couldStand = !CantStand(legs);
        legs.Disabled = disabled;
        Dirty(uid, legs);

        if (couldStand && CantStand(legs))
        {
            legs.ForcedDown = true;

            if (HasComp<CrawlerComponent>(uid))
                _stun.TryKnockdown(uid, null, autoStand: false, drop: false, force: true);
            else
                _standing.Down(uid, force: true);
        }
        else if (!couldStand && !CantStand(legs) && legs.ForcedDown)
        {
            legs.ForcedDown = false;

            if (!RemComp<KnockedDownComponent>(uid))
                _standing.Stand(uid);
        }

        RefreshMobility(uid);
    }

    private void OnStandAttempt(Entity<LegMobilityComponent> ent, ref StandAttemptEvent args)
    {
        if (CantStand(ent.Comp))
            args.Cancel();
    }

    private void OnStandUpAttempt(Entity<LegMobilityComponent> ent, ref StandUpAttemptEvent args)
    {
        if (args.Cancelled || !CantStand(ent.Comp))
            return;

        args.Cancelled = true;
        args.Autostand = false;
        args.Message = (Loc.GetString("leg-mobility-cannot-stand"), PopupType.SmallCaution);
    }

    private void OnRefreshSpeed(Entity<LegMobilityComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        var legs = ent.Comp;

        if (CantStand(legs))
        {
            if (CountArms(ent) == 1)
                args.ModifySpeed(legs.OneArmCrawlModifier);
            else
                args.ModifySpeed(legs.CrawlModifier);

            return;
        }

        args.ModifySpeed(Side(legs, LegParts.LegLeft, LegParts.FootLeft) * Side(legs, LegParts.LegRight, LegParts.FootRight));
    }

    private void OnUpdateCanMove(Entity<LegMobilityComponent> ent, ref UpdateCanMoveEvent args)
    {
        if (CantStand(ent.Comp) && CountArms(ent) == 0)
            args.Cancel();
    }

    public void RefreshMobility(EntityUid uid)
    {
        _movement.RefreshMovementSpeedModifiers(uid);
        _actionBlocker.UpdateCanMove(uid);
    }

    private int CountArms(EntityUid uid)
    {
        if (!TryComp<LimbLossComponent>(uid, out var loss))
            return 2;

        var count = 0;
        var unusable = loss.Missing | loss.Disabled;
        if ((unusable & LimbParts.ArmLeft) == 0)
            count++;

        if ((unusable & LimbParts.ArmRight) == 0)
            count++;

        return count;
    }

    private static float Side(LegMobilityComponent legs, LegParts leg, LegParts foot)
    {
        var usable = Usable(legs);
        if ((usable & leg) == 0)
            return legs.MissingLegModifier;

        return (usable & foot) == 0 ? legs.MissingFootModifier : 1f;
    }
}
