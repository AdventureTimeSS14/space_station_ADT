using System.Numerics;
using Content.Shared.ADT.Body;
using Content.Shared.Body;
using Robust.Client.GameObjects;
using Robust.Shared.Containers;

namespace Content.Client.ADT.Body;

public sealed class ADTDetachedLimbVisualsSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private SharedContainerSystem _container = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTDetachedLimbComponent, EntInsertedIntoContainerMessage>(OnInserted);
    }

    private void OnInserted(Entity<ADTDetachedLimbComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID != BodyComponent.ContainerID)
            return;

        if (!TryComp<SpriteComponent>(ent, out var sprite) || !TryGetOffset(ent, out var offset))
            return;

        _sprite.SetOffset((ent.Owner, sprite), offset);
    }

    private bool TryGetOffset(Entity<ADTDetachedLimbComponent> ent, out Vector2 offset)
    {
        offset = Vector2.Zero;

        if (!_container.TryGetContainer(ent, BodyComponent.ContainerID, out var container))
            return false;

        var found = false;
        foreach (var contained in container.ContainedEntities)
        {
            if (!TryComp<OrganComponent>(contained, out var organ)
                || organ.Category is not { } category
                || !ent.Comp.Offsets.TryGetValue(category, out var value))
                continue;

            offset = value;
            found = true;

            if (HasComp<ParentOrganComponent>(contained))
                return true;
        }

        return found;
    }
}
