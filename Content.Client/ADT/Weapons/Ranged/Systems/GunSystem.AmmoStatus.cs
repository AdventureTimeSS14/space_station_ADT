using Content.Client.Items;
using Content.Client.Weapons.Ranged.UI;
using Content.Shared._RMC14.Weapons.Ranged.Flamer;
using Content.Shared.Weapons.Ranged;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;

namespace Content.Client.Weapons.Ranged.Systems;

public sealed partial class GunSystem
{
    private void InitializeADTAmmoStatus()
    {
        Subs.ItemStatus<RMCFlamerAmmoProviderComponent>(ent =>
            CreateAmmoStatus(ent, "adt-ammo-status-fuel"));
    }

    private void AppendMagazineAmmoStatus(EntityUid uid, ref ItemStatusCollectMessage args)
    {
        if (TryComp<BallisticAmmoProviderComponent>(uid, out var ballistic))
        {
            args.Controls.Add(new MagazineStatusControl((uid, ballistic)));
            return;
        }

        if (HasComp<MagazineAmmoProviderComponent>(uid) &&
            !HasComp<ChamberMagazineAmmoProviderComponent>(uid))
        {
            args.Controls.Add(CreateAmmoStatus(uid, "magazine-status-rounds"));
        }
    }

    private MagazineStatusControl CreateAmmoStatus(EntityUid uid, string localizationKey)
    {
        return new MagazineStatusControl(() =>
        {
            var ammo = new GetAmmoCountEvent();
            RaiseLocalEvent(uid, ref ammo, false);
            return new MagazineStatusControl.Data(ammo.Count, ammo.Capacity);
        }, localizationKey);
    }
}
