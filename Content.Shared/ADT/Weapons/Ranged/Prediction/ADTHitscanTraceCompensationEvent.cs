using System.Numerics;
using Robust.Shared.Map;
using Robust.Shared.Physics;

namespace Content.Shared.ADT.Weapons.Ranged.Prediction;

[ByRefEvent]
public record struct ADTHitscanTraceCompensationEvent(
    EntityUid Gun,
    EntityUid? Shooter,
    MapCoordinates Origin,
    Vector2 Direction,
    float Distance,
    int CollisionMask,
    List<RayCastResults> Results);
