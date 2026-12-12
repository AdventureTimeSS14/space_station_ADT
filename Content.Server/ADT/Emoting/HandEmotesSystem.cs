using Content.Server._RMC14.Atmos;
using Content.Server.Buckle.Systems;
using Content.Shared.ADT.Emoting;
using Content.Shared.ADT.Systems.PickupHumans;
using Content.Shared.Bed.Sleep;
using Content.Shared.Interaction;

namespace Content.Server.ADT.Emoting;

public sealed class HandEmotesSystem : SharedHandEmotesSystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HandEmotesComponent, InteractHandEvent>(OnInteractHand,
            after: new[] { typeof(BuckleSystem), typeof(RMCFlammableSystem), typeof(SleepingSystem), typeof(PickupHumansSystem) });
    }
}
