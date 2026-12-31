using System.Numerics;
using Content.Shared.Whitelist;
using Robust.Shared.Map;
using Robust.Shared.Physics.Events;

namespace Content.Shared.ADT.ImpactShield;

public sealed class ADTImpactShieldSystem : EntitySystem
{
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private const float SearchRange = 5f;

    private readonly HashSet<Entity<ADTImpactShieldComponent>> _shields = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTImpactShieldComponent, PreventCollideEvent>(OnPreventCollide);
    }

    private void OnPreventCollide(Entity<ADTImpactShieldComponent> ent, ref PreventCollideEvent args)
    {
        if (ent.Comp.PassProjectiles != null && _whitelist.IsWhitelistPass(ent.Comp.PassProjectiles, args.OtherEntity))
            args.Cancelled = true;
    }

    public bool IsShielded(EntityUid target, MapCoordinates from)
    {
        if (Transform(target).GridUid is not { } grid)
            return false;

        var position = _transform.GetMapCoordinates(target);

        if (position.MapId != from.MapId)
            return false;

        _shields.Clear();
        _lookup.GetEntitiesInRange(position, SearchRange, _shields, LookupFlags.Static);

        var path = from.Position - position.Position;
        var length = path.LengthSquared();

        if (length < 0.01f)
            return false;

        foreach (var shield in _shields)
        {
            if (Transform(shield).GridUid != grid)
                continue;

            var offset = _transform.GetMapCoordinates(shield).Position - position.Position;

            if (offset.Length() > shield.Comp.Depth)
                continue;

            var progress = Vector2.Dot(offset, path) / length;

            if (progress <= 0f)
                continue;

            if ((path * Math.Min(progress, 1f) - offset).Length() <= shield.Comp.Radius)
                return true;
        }

        return false;
    }
}
