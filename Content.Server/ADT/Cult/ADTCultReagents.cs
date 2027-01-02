using Content.Goobstation.Shared.LightDetection.Components;
using Content.Shared.ADT.Cult;
using Content.Shared.Chemistry.Reaction;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.EntityEffects;
using Content.Shared.FixedPoint;
using Content.Shared.Maps;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Spawners;

namespace Content.Server.ADT.Cult;

public sealed partial class ADTCultPurgeEffectSystem : EntityEffectSystem<ADTCultistComponent, ADTCultPurge>
{
    [Dependency] private ADTCultSystem _cult = default!;

    protected override void Effect(Entity<ADTCultistComponent> entity, ref EntityEffectEvent<ADTCultPurge> args)
    {
        _cult.TryHolyWaterPurge(entity, args.Effect.ProtectingAspect);
    }
}

[DataDefinition]
public sealed partial class ADTCultConsecrateTileReaction : ITileReaction
{
    [DataField]
    public EntProtoId Prototype = "ADTCultHolyTile";

    [DataField]
    public string? Aspect;

    [DataField]
    public float SecondsPerUnit = 60;

    [DataField]
    public float MaxSeconds = 900;

    public FixedPoint2 TileReact(TileRef tile,
        ReagentPrototype reagent,
        FixedPoint2 reactVolume,
        IEntityManager entityManager,
        List<ReagentData>? data)
    {
        if (Aspect != null && !entityManager.System<ADTCultSystem>().IsAspectActive(Aspect))
            return FixedPoint2.Zero;

        var coordinates = entityManager.System<TurfSystem>().GetTileCenter(tile);
        var seconds = reactVolume.Float() * SecondsPerUnit;

        foreach (var existing in entityManager.System<EntityLookupSystem>().GetEntitiesInRange<ADTCultHolyTileComponent>(coordinates, 0.3f))
        {
            var lifetime = entityManager.EnsureComponent<TimedDespawnComponent>(existing);
            lifetime.Lifetime = Math.Min(MaxSeconds, lifetime.Lifetime + seconds);
            return FixedPoint2.Zero;
        }

        var spawned = entityManager.SpawnEntity(Prototype, coordinates);
        entityManager.EnsureComponent<LightDetectionComponent>(spawned);
        entityManager.EnsureComponent<TimedDespawnComponent>(spawned).Lifetime = Math.Min(MaxSeconds, seconds);
        return FixedPoint2.Zero;
    }
}
