using Content.Shared.ADT.Item.Components;
using Content.Shared.Item;

namespace Content.Shared.ADT.Item.Systems;

public sealed class ADTPickupBlockedSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTPickupBlockedComponent, GettingPickedUpAttemptEvent>(OnPickupAttempt);
    }

    private void OnPickupAttempt(Entity<ADTPickupBlockedComponent> ent, ref GettingPickedUpAttemptEvent args)
    {
        args.Cancel();
    }
}
