using Content.Server.Atmos.EntitySystems;
using Content.Shared.ADT.FlamingDrinks;
using Content.Shared.Atmos.Components;

namespace Content.Server.ADT.FlamingDrinks;

public sealed class ADTFlamingDrinkSystem : SharedADTFlamingDrinkSystem
{
    [Dependency] private FlammableSystem _flammable = default!;

    protected override void IgniteUser(Entity<ADTFlamingDrinkComponent> ent, EntityUid user)
    {
        if (!TryComp<FlammableComponent>(user, out var flammable))
            return;

        _flammable.AdjustFireStacks(user, ent.Comp.ClumsyFireStacks, flammable);
        _flammable.Ignite(user, ent, flammable);
    }
}
