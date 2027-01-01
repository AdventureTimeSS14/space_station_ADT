using Content.Shared.Hands;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared.Timing;

namespace Content.Shared.ADT.Weapons.Melee.HeldShootBlock;

public sealed class ADTHeldShootBlockSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    private static readonly TimeSpan PopupInterval = TimeSpan.FromSeconds(1);

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTHeldShootBlockComponent, GotEquippedHandEvent>(OnEquipped);
        SubscribeLocalEvent<ADTHeldShootBlockComponent, GotUnequippedHandEvent>(OnUnequipped);
        SubscribeLocalEvent<ADTHeldShootBlockedComponent, ShotAttemptedEvent>(OnShotAttempted);
    }

    private void OnEquipped(Entity<ADTHeldShootBlockComponent> ent, ref GotEquippedHandEvent args)
    {
        EnsureComp<ADTHeldShootBlockedComponent>(args.User).Item = ent;
    }

    private void OnUnequipped(Entity<ADTHeldShootBlockComponent> ent, ref GotUnequippedHandEvent args)
    {
        foreach (var held in _hands.EnumerateHeld(args.User))
        {
            if (held == ent.Owner || !HasComp<ADTHeldShootBlockComponent>(held))
                continue;

            EnsureComp<ADTHeldShootBlockedComponent>(args.User).Item = held;
            return;
        }

        RemComp<ADTHeldShootBlockedComponent>(args.User);
    }

    private void OnShotAttempted(Entity<ADTHeldShootBlockedComponent> ent, ref ShotAttemptedEvent args)
    {
        args.Cancel();

        if (_timing.CurTime < ent.Comp.NextPopup || !TryComp<ADTHeldShootBlockComponent>(ent.Comp.Item, out var block))
            return;

        ent.Comp.NextPopup = _timing.CurTime + PopupInterval;
        _popup.PopupClient(Loc.GetString(block.Popup, ("item", ent.Comp.Item)), ent, ent);
    }
}
