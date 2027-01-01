using System.Numerics;
using Content.Client.Items;
using Content.Client.Weapons.Ranged.Components;
using Content.Client.Weapons.Ranged.UI;
using Content.Shared._RMC14.Weapons.Ranged.Flamer;
using Content.Shared.Weapons.Ranged;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.Weapons.Ranged.Systems;

public sealed partial class GunSystem
{
    private void InitializeADTAmmoStatus()
    {
        Subs.ItemStatus<MagazineAmmoProviderComponent>(ent =>
            HasComp<AmmoCounterComponent>(ent) &&
            !HasComp<ChamberMagazineAmmoProviderComponent>(ent) &&
            !HasComp<BallisticAmmoProviderComponent>(ent)
                ? CreateAmmoStatus(ent, "magazine-status-rounds")
                : null);
        Subs.ItemStatus<RMCFlamerAmmoProviderComponent>(ent =>
            CreateAmmoStatus(ent, "adt-ammo-status-fuel"));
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

    private sealed class AmmoStatusRow : BoxContainer
    {
        public AmmoStatusRow()
        {
            SeparationOverride = 0;
        }

        protected override Vector2 MeasureOverride(Vector2 availableSize)
        {
            // Reserve the counter width before the icons decide how many rounds fit per row.
            var icons = GetChild(0);
            var counter = GetChild(1);
            counter.Measure(availableSize);
            icons.Measure(new Vector2(Math.Max(0, availableSize.X - counter.DesiredSize.X), availableSize.Y));

            return new Vector2(icons.DesiredSize.X + counter.DesiredSize.X,
                Math.Max(icons.DesiredSize.Y, counter.DesiredSize.Y));
        }
    }
}
