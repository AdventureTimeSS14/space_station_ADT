using System.Diagnostics.CodeAnalysis;
using Content.Shared.ADT.Heretic.Components.Moon;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Mindshield.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;

namespace Content.Server.ADT.Heretic.Systems.Moon;

public sealed partial class HereticMoonSystem
{
    [Dependency] private readonly InventorySystem _inventory = default!;
    [Dependency] private readonly SharedHandsSystem _hands = default!;

    private void InitializeAmulet()
    {
        SubscribeLocalEvent<MoonAmuletComponent, GotEquippedEvent>(OnAmuletEquipped);
        SubscribeLocalEvent<MoonAmuletComponent, GotUnequippedEvent>(OnAmuletUnequipped);
        SubscribeLocalEvent<MoonAmuletComponent, ExaminedEvent>(OnAmuletExamined);
        SubscribeLocalEvent<MoonAmuletComponent, AfterInteractEvent>(OnAmuletAfterInteract);
    }

    private void OnAmuletEquipped(Entity<MoonAmuletComponent> ent, ref GotEquippedEvent args)
    {
        if (args.Slot != ent.Comp.Slot)
            return;

        var wearer = args.EquipTarget;
        if (TryComp<MoonPassiveComponent>(wearer, out var passive))
        {
            passive.AmuletEquipped = true;
            Dirty(wearer, passive);
            return;
        }

        if (!HasComp<MobStateComponent>(wearer) || IsHereticOrLunatic(wearer))
            return;

        AdjustSanity(wearer, -ent.Comp.WearerSanityDamage);
        _popup.PopupEntity(Loc.GetString("heretic-amulet-victim"), wearer, wearer, PopupType.Medium);
    }

    private void OnAmuletUnequipped(Entity<MoonAmuletComponent> ent, ref GotUnequippedEvent args)
    {
        if (args.Slot != ent.Comp.Slot || !TryComp<MoonPassiveComponent>(args.EquipTarget, out var passive))
            return;

        passive.AmuletEquipped = false;
        Dirty(args.EquipTarget, passive);
    }

    private void OnAmuletExamined(Entity<MoonAmuletComponent> ent, ref ExaminedEvent args)
    {
        if (IsHereticOrLunatic(args.Examiner))
            args.PushMarkup(Loc.GetString("heretic-amulet-examine-heretic"));
    }

    private void OnAmuletAfterInteract(Entity<MoonAmuletComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled ||
            args.Target is not { } target ||
            target == args.User ||
            !HasComp<MobStateComponent>(target) ||
            !IsHereticOrLunatic(args.User))
            return;

        args.Handled = true;
        ChannelAmulet(args.User, target, ent.Comp);
    }

    public bool TryGetAmulet(EntityUid user, [NotNullWhen(true)] out MoonAmuletComponent? amulet)
    {
        if (_hands.GetActiveItem(user) is { } held && TryComp(held, out amulet))
            return true;

        var slots = _inventory.GetSlotEnumerator(user);
        while (slots.NextItem(out var item))
        {
            if (TryComp(item, out amulet))
                return true;
        }

        amulet = null;
        return false;
    }

    public void ChannelAmulet(EntityUid user, EntityUid target)
    {
        if (TryGetAmulet(user, out var amulet))
            ChannelAmulet(user, target, amulet);
    }

    private void ChannelAmulet(EntityUid user, EntityUid target, MoonAmuletComponent amulet)
    {
        if (!HasComp<MobStateComponent>(target))
        {
            _damage.TryChangeDamage(target, amulet.ObjectDamage, origin: user);
            return;
        }

        if (IsHereticOrLunatic(target))
        {
            _popup.PopupEntity(Loc.GetString("heretic-amulet-resist"), user, user, PopupType.Medium);
            return;
        }

        if (HasComp<MoonConvertedComponent>(target) || Status.HasStatusEffect(target, amulet.MindShieldStatus))
        {
            _popup.PopupEntity(Loc.GetString("heretic-amulet-damaging"), user, user, PopupType.Medium);
            _damage.TryChangeDamage(target, amulet.ConvertedDamage, origin: user);
            return;
        }

        if (GetSanity(target) > amulet.ConvertThreshold)
        {
            _popup.PopupEntity(Loc.GetString("heretic-amulet-too-strong"), user, user, PopupType.Medium);
            AdjustSanity(target, -amulet.ResistedSanityDamage);
            return;
        }

        if (HasComp<MindShieldComponent>(target))
        {
            _popup.PopupEntity(Loc.GetString("heretic-amulet-mindshield"), user, user, PopupType.Medium);
            Status.TryAddStatusEffectDuration(target, amulet.MindShieldStatus, amulet.MindShieldStatusTime);
            return;
        }

        _popup.PopupEntity(Loc.GetString("heretic-amulet-bends"), user, user, PopupType.Medium);
        ConvertToLunatic(target, user);
        _damage.TryChangeDamage(target, amulet.ConvertHeal, true, false, origin: user);
    }
}
