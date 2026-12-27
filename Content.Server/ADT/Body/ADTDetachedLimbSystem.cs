using Content.Shared.ADT.Body;
using Content.Shared.Body;
using Robust.Shared.Containers;

namespace Content.Server.ADT.Body;

public sealed class ADTDetachedLimbSystem : EntitySystem
{
    [Dependency] private MetaDataSystem _metaData = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTDetachedLimbComponent, EntInsertedIntoContainerMessage>(OnInserted);
    }

    private void OnInserted(Entity<ADTDetachedLimbComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (ent.Comp.Named || args.Container.ID != BodyComponent.ContainerID)
            return;

        if (!HasComp<OrganComponent>(args.Entity))
            return;

        ent.Comp.Named = true;

        var organMeta = MetaData(args.Entity);
        _metaData.SetEntityName(ent, organMeta.EntityName);
        _metaData.SetEntityDescription(ent, organMeta.EntityDescription);
    }
}
