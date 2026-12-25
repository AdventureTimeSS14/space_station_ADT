using Content.Shared.Chemistry.Components;
using Content.Shared.Containers;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Whitelist;
using Robust.Shared.Containers;

namespace Content.Shared.ADT.Containers;

public sealed class ADTConnectedContainerHandsSystem : EntitySystem
{
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<ADTConnectedContainerHandsComponent, GetConnectedContainerEvent>(
            OnGettingConnectedContainer,
            after: [typeof(SlotBasedConnectedContainerSystem)]);
    }

    private void OnGettingConnectedContainer(Entity<ADTConnectedContainerHandsComponent> ent,
        ref GetConnectedContainerEvent args)
    {
        if (args.ContainerEntity != null)
            return;

        if (!TryComp<SlotBasedConnectedContainerComponent>(ent.Owner, out var connected))
            return;

        if (!_containers.TryGetContainingContainer((ent.Owner, null, null), out var container))
            return;

        foreach (var item in _hands.EnumerateHeld((container.Owner, null)))
        {
            if (_whitelist.IsWhitelistFailOrNull(connected.ContainerWhitelist, item))
                continue;

            args.ContainerEntity = item;
            return;
        }
    }
}
