using System.Linq;
using System.Numerics;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Shared.Body;

public sealed partial class InitialBodySystem : EntitySystem
{
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private OrganRelationSystem _organRelation = default!;
    [Dependency] private BodySystem _body = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<InitialBodyComponent, MapInitEvent>(OnMapInit);
    }

    public bool HasInitialOrgan(EntityUid owner, ProtoId<OrganCategoryPrototype> category)
    {
        return HasComp<BodyComponent>(owner) && TryComp<InitialBodyComponent>(owner, out var initial) &&
            initial.Organs.ContainsKey(category);
    }

    /// <summary>Restores a missing organ from the body's original anatomy if its attachment point exists.</summary>
    public bool TryRestoreOrgan(EntityUid owner, ProtoId<OrganCategoryPrototype> category) =>
        TryRestoreOrgan(owner, category, out _);

    public bool TryRestoreOrgan(EntityUid owner, ProtoId<OrganCategoryPrototype> category, out EntityUid restored)
    {
        restored = EntityUid.Invalid;
        if (!TryComp<BodyComponent>(owner, out var body) ||
            !TryComp<InitialBodyComponent>(owner, out var initial) ||
            !initial.Organs.TryGetValue(category, out var prototype) ||
            !_container.TryGetContainer(owner, BodyComponent.ContainerID, out var container))
            return false;

        var organs = _body.EnumerateOrgans<OrganComponent>((owner, body)).ToArray();
        if (organs.Any(organ => organ.Comp1.Category == category))
            return false;

        EntityUid? parent = null;
        if (initial.Relationships != null)
        {
            foreach (var (parentCategory, children) in initial.Relationships)
            {
                if (!children.Contains(category))
                    continue;

                var attachment = organs.FirstOrDefault(organ => organ.Comp1.Category == parentCategory);
                if (attachment.Comp1 == null || !HasComp<ParentOrganComponent>(attachment.Owner))
                    return false;

                parent = attachment.Owner;
                break;
            }
        }

        var organUid = Spawn(prototype, new EntityCoordinates(owner, Vector2.Zero));
        if ((parent.HasValue && !HasComp<ChildOrganComponent>(organUid)) || !_container.Insert(organUid, container))
        {
            Del(organUid);
            return false;
        }

        if (parent is { } parentUid)
            _organRelation.Relate(parentUid, organUid);

        restored = organUid;
        return true;
    }

    private void OnMapInit(Entity<InitialBodyComponent> ent, ref MapInitEvent args)
    {
        if (!TryComp<ContainerManagerComponent>(ent, out var containerComp))
            return;

        if (TerminatingOrDeleted(ent) || !Exists(ent))
            return;

        if (!_container.TryGetContainer(ent, BodyComponent.ContainerID, out var container, containerComp))
        {
            Log.Error($"Entity {ToPrettyString(ent)} with a {nameof(InitialBodyComponent)} is missing a container ({BodyComponent.ContainerID}).");
            return;
        }

        var xform = Transform(ent);
        var coords = new EntityCoordinates(ent, Vector2.Zero);
        var spawned = new Dictionary<ProtoId<OrganCategoryPrototype>, EntityUid>();

        foreach (var (part, proto) in ent.Comp.Organs)
        {
            // TODO: When e#6192 is merged replace this all with TrySpawnInContainer...
            var spawn = Spawn(proto, coords);

            if (!_container.Insert(spawn, container, containerXform: xform))
            {
                Log.Error($"Entity {ToPrettyString(ent)} with a {nameof(InitialBodyComponent)} failed to insert an entity: {ToPrettyString(spawn)}.\n");
                Del(spawn);
                continue;
            }

            spawned[part] = spawn;
        }

        if (ent.Comp.Relationships is null)
            return;

        foreach (var (partId, parentUid) in spawned)
        {
            if (!ent.Comp.Relationships.TryGetValue(partId, out var children))
                continue;

            foreach (var childId in children)
            {
                if (!spawned.TryGetValue(childId, out var childUid))
                    continue;

                _organRelation.Relate(parentUid, childUid);
            }
        }
    }
}
