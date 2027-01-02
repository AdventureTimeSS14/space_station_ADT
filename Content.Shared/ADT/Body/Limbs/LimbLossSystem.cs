using Content.Shared.ADT.Body.Legs;
using Content.Shared.Body;
using Content.Shared.Humanoid;
using Content.Shared.Interaction.Events;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Robust.Shared.Timing;

namespace Content.Shared.ADT.Body.Limbs;

public sealed partial class LimbLossSystem : EntitySystem
{
    private const string GlovesSlot = "gloves";
    private const string ShoesSlot = "shoes";
    private const LimbParts BothHands = LimbParts.HandLeft | LimbParts.HandRight;
    private const LimbParts BothFeet = LimbParts.FootLeft | LimbParts.FootRight;
    private const LimbParts ArmParts = LimbParts.ArmLeft | LimbParts.ArmRight;
    private const LimbParts BothLegs = LimbParts.LegLeft | LimbParts.LegRight;

    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private LegMobilitySystem _legMobility = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<LimbOrganComponent, OrganGotInsertedEvent>(OnGotInserted);
        SubscribeLocalEvent<LimbOrganComponent, OrganGotRemovedEvent>(OnGotRemoved);
        SubscribeLocalEvent<LimbLossComponent, IsEquippingTargetAttemptEvent>(OnEquipAttempt);
        SubscribeLocalEvent<LimbLossComponent, AttackAttemptEvent>(OnAttackAttempt);
    }

    private void OnGotInserted(Entity<LimbOrganComponent> ent, ref OrganGotInsertedEvent args)
    {
        if (_timing.ApplyingState || !TryComp<LimbLossComponent>(args.Target, out var loss))
            return;

        loss.Missing &= ~ent.Comp.Part;
        Dirty(args.Target, loss);

        if ((ent.Comp.Part & ArmParts) != 0)
            _legMobility.RefreshMobility(args.Target);

        SetLayerDisabled(ent, args.Target, false);
    }

    private void OnGotRemoved(Entity<LimbOrganComponent> ent, ref OrganGotRemovedEvent args)
    {
        if (_timing.ApplyingState
            || LifeStage(args.Target) >= EntityLifeStage.Terminating
            || !HasComp<HumanoidProfileComponent>(args.Target))
            return;

        var loss = EnsureComp<LimbLossComponent>(args.Target);
        loss.Missing |= ent.Comp.Part;
        Dirty(args.Target, loss);

        if ((ent.Comp.Part & ArmParts) != 0)
            _legMobility.RefreshMobility(args.Target);

        SetLayerDisabled(ent, args.Target, true);

        if ((ent.Comp.Part & LimbParts.Hands) != 0)
        {
            if (AllLost(loss, BothHands))
                _inventory.TryUnequip(args.Target, GlovesSlot, silent: true, force: true);
        }
        else if (AllLost(loss, BothFeet))
        {
            _inventory.TryUnequip(args.Target, ShoesSlot, silent: true, force: true);
        }
    }

    private void OnEquipAttempt(Entity<LimbLossComponent> ent, ref IsEquippingTargetAttemptEvent args)
    {
        if (args.Slot == GlovesSlot && AllLost(ent.Comp, BothHands))
        {
            args.Reason = "limb-loss-cannot-equip-gloves";
            args.Cancel();
        }
        else if (args.Slot == ShoesSlot && AllLost(ent.Comp, BothFeet))
        {
            args.Reason = "limb-loss-cannot-equip-shoes";
            args.Cancel();
        }
    }

    private void OnAttackAttempt(Entity<LimbLossComponent> ent, ref AttackAttemptEvent args)
    {
        if (args.Weapon is { } weapon
            && weapon.Owner != ent.Owner
            && (!_inventory.TryGetSlotEntity(ent.Owner, GlovesSlot, out var gloves) || gloves != weapon.Owner))
            return;

        if (!HasNoHands(ent.Owner))
            return;

        args.Cancel();
    }

    public bool HasNoHands(Entity<LimbLossComponent?> ent)
    {
        return Resolve(ent, ref ent.Comp, false)
               && AnyUnusable(ent.Comp, LimbParts.ArmLeft | LimbParts.HandLeft)
               && AnyUnusable(ent.Comp, LimbParts.ArmRight | LimbParts.HandRight);
    }

    public bool CanResistGrab(Entity<LimbLossComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return true;

        return !HasNoHands(ent) || ((ent.Comp.Missing | ent.Comp.Disabled) & BothLegs) != BothLegs;
    }

    private static bool AnyUnusable(LimbLossComponent loss, LimbParts parts)
    {
        return ((loss.Missing | loss.Disabled) & parts) != 0;
    }

    public void SetDisabled(EntityUid body, LimbParts disabled)
    {
        if (!TryComp<LimbLossComponent>(body, out var loss))
        {
            if (disabled == LimbParts.None)
                return;

            loss = EnsureComp<LimbLossComponent>(body);
        }

        if (loss.Disabled == disabled)
            return;

        loss.Disabled = disabled;
        Dirty(body, loss);
        _legMobility.RefreshMobility(body);
    }

    private static bool AllLost(LimbLossComponent loss, LimbParts parts)
    {
        return (loss.Missing & parts) == parts;
    }

    private void SetLayerDisabled(EntityUid organ, EntityUid body, bool disabled)
    {
        if (TryComp<VisualOrganComponent>(organ, out var visual))
            _appearance.SetData(body, visual.Layer, disabled);
    }
}
