using Content.Server.ADT.Heretic.Components;
using Content.Server.Polymorph.Systems;
using Content.Server.Popups;
using Content.Shared.ADT.Heretic.Abilities;
using Content.Shared.ADT.Heretic.Systems;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Item;
using Content.Shared.Maps;
using Content.Shared.Mobs.Components;
using Content.Shared.Polymorph.Components;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Heretic.Abilities;

public sealed partial class HereticSpacePhaseSystem : EntitySystem
{
    [Dependency] private readonly SharedHereticSystem _heretic = default!;
    [Dependency] private readonly PolymorphSystem _poly = default!;
    [Dependency] private readonly SharedMapSystem _map = default!;
    [Dependency] private readonly TurfSystem _turf = default!;
    [Dependency] private readonly PopupSystem _popup = default!;
    [Dependency] private readonly SharedHandsSystem _hands = default!;
    [Dependency] private readonly SharedContainerSystem _container = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<EventHereticSpacePhase>(OnPhase);
        SubscribeLocalEvent<SpacePhaseComponent, PickupAttemptEvent>(OnPickupAttempt);
        SubscribeLocalEvent<SpacePhaseComponent, MeleeAttackEvent>(OnMeleeAttack);
        SubscribeLocalEvent<SpacePhaseComponent, ShotAttemptedEvent>(OnShotAttempted);
    }

    private void OnPhase(EventHereticSpacePhase args)
    {
        if (args.Handled)
            return;
        if (!_heretic.TryGetHereticComponent(args.Performer, out _, out _))
            return;

        var xform = Transform(args.Performer);
        bool isSpace;
        if (xform.GridUid == null)
            isSpace = true;
        else if (TryComp(xform.GridUid.Value, out MapGridComponent? grid))
            isSpace = _turf.IsSpace(_map.GetTileRef(xform.GridUid.Value, grid, xform.Coordinates));
        else
            isSpace = true;

        if (!isSpace)
        {
            _popup.PopupEntity(Loc.GetString("heretic-space-phase-need-space"), args.Performer, args.Performer);
            return;
        }

        args.Handled = true;
        var morphed = _poly.PolymorphEntity(args.Performer, "SpaceCrawlMoon");
        if (morphed == null)
            return;

        var body = morphed.Value;
        EnsureComp<SpacePhaseComponent>(body);

        if (TryComp<HandsComponent>(body, out var handsComp))
        {
            if (handsComp.Hands.Count == 0)
            {
                _hands.AddHand((body, handsComp), "left", HandLocation.Left);
                _hands.AddHand((body, handsComp), "right", HandLocation.Right);
            }

            foreach (var handName in handsComp.Hands.Keys)
            {
                var handItem = Spawn("HereticSpaceHands", Transform(body).Coordinates);
                if (!_hands.TryPickup(body, handItem, handName, checkActionBlocker: false, handsComp: handsComp))
                {
                    QueueDel(handItem);
                }
            }
        }
    }

    private void OnPickupAttempt(Entity<SpacePhaseComponent> ent, ref PickupAttemptEvent args)
    {
        if (HasComp<MobStateComponent>(args.Item))
        {
            args.Cancel();
            return;
        }

        ConsumeAction(ent);
    }

    private void OnMeleeAttack(Entity<SpacePhaseComponent> ent, ref MeleeAttackEvent args)
    {
        ConsumeAction(ent);
    }

    private void OnShotAttempted(Entity<SpacePhaseComponent> ent, ref ShotAttemptedEvent args)
    {
        if (args.Cancelled)
            return;

        ConsumeAction(ent);
    }

    private void ConsumeAction(Entity<SpacePhaseComponent> ent)
    {
        if (ent.Comp.ActionsRemaining <= 0)
            return;

        ent.Comp.ActionsRemaining--;

        if (ent.Comp.ActionsRemaining > 0)
            return;

        if (TryComp<PolymorphedEntityComponent>(ent.Owner, out var morphed))
            _poly.Revert((ent.Owner, morphed));
    }
}
