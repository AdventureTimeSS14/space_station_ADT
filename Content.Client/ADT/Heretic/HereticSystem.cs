using Content.Shared.ADT.Heretic.Systems;
using Content.Shared.Heretic;

namespace Content.Client.ADT.Heretic;

public sealed class HereticSystem : SharedHereticSystem
{
    public event Action<EntityUid>? OnHereticUpdated;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HereticComponent, AfterAutoHandleStateEvent>(OnHereticAfterState);
    }

    private void OnHereticAfterState(Entity<HereticComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        OnHereticUpdated?.Invoke(ent.Owner);
    }
}
