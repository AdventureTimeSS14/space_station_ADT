using Content.Shared.ADT.Body.Prosthesis;
using Content.Shared.ADT.Surgery.Components;

namespace Content.Shared.Body;

public sealed partial class BodySystem
{
    [Dependency] private DetachableOrganSystem _detachableOrgan = default!;
    [Dependency] private RoboticPartSystem _roboticPart = default!;
    [Dependency] private EntityQuery<DetachableOrganComponent> _detachableQuery = default!;

    public bool TryRemoveOrgan(Entity<OrganComponent?> organ)
    {
        if (!_organQuery.Resolve(organ, ref organ.Comp, false))
            return false;

        if (_detachableQuery.HasComp(organ))
            return _detachableOrgan.Detach(organ.Owner) != null;

        if (organ.Comp.Body is not { } bodyUid)
            return false;

        if (!_bodyQuery.TryComp(bodyUid, out var bodyComp) || bodyComp.Organs == null)
            return false;

        return _container.Remove(organ.Owner, bodyComp.Organs);
    }

    public bool CanInsertOrgan(EntityUid body, EntityUid organ)
    {
        if (!TryComp<ADTSurgicalAnatomyComponent>(body, out var anatomy) || !anatomy.Closed || _detachableQuery.HasComp(organ))
            return true;

        if (!_organQuery.TryComp(organ, out var organComp) || organComp.Category is not { } category)
            return false;

        if (anatomy.AllowedCategories.Contains(category))
            return true;

        if (!TryComp<InitialBodyComponent>(body, out var initialBody))
            return false;

        var organs = initialBody.Organs;
        return organs.ContainsKey(category) && _roboticPart.IsRobotic(organ);
    }

    public bool TryInsertOrgan(Entity<BodyComponent?> body, EntityUid organ, EntityUid? parentOrgan = null)
    {
        if (!_bodyQuery.Resolve(body, ref body.Comp, false) || body.Comp.Organs == null)
            return false;

        if (!CanInsertOrgan(body.Owner, organ))
            return false;

        if (parentOrgan is { } parent && _detachableQuery.HasComp(organ))
            return _detachableOrgan.Attach(organ, body.Owner, parent);

        return _container.Insert(organ, body.Comp.Organs);
    }
}
